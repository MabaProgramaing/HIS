using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Analytics;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record ConsumptionRowDto(
    Guid MedicationConceptId,
    string MedicationName,
    string MedicationCode,
    decimal QuantityDispensed,
    decimal QuantityReturned,
    decimal QuantityWasted,
    decimal NetQuantity,
    int DispenseCount,
    int PatientCount,
    bool IsControlled,
    bool IsHighAlert);

/// <summary>
/// Consumption over a period (spec §46.3). Returned and wasted are reported beside dispensed rather
/// than folded into it: "we issued 400" and "we issued 400 and 90 came back" describe very different
/// months, and only the second is actionable.
/// </summary>
public sealed record ConsumptionReportDto(
    DateOnly FromDate,
    DateOnly ToDate,
    decimal TotalDispensed,
    decimal TotalReturned,
    decimal TotalWasted,
    IReadOnlyList<ConsumptionRowDto> Rows);

/// <summary>
/// How long the pharmacy takes (spec §46.4). Medians as well as means, because a handful of orders
/// stuck behind a clarification will drag an average somewhere no individual order ever was.
/// </summary>
public sealed record TurnaroundReportDto(
    DateOnly FromDate,
    DateOnly ToDate,
    int OrdersReceived,
    int OrdersVerified,
    int OrdersDispensed,
    decimal? AverageVerificationMinutes,
    decimal? MedianVerificationMinutes,
    decimal? AverageDispenseMinutes,
    decimal? MedianDispenseMinutes,
    int VerifiedWithinTargetCount,
    int TargetMinutes);

public sealed record WorkloadRowDto(
    Guid? PharmacyLocationId,
    string PharmacyLocationName,
    Guid? UserId,
    string UserName,
    int VerificationCount,
    int DispenseCount,
    int InterventionCount,
    int PreparationCount);

// ---- Consumption --------------------------------------------------------------------------------

public sealed record GetConsumptionReportQuery(
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    Guid? PharmacyLocationId = null,
    bool ControlledOnly = false,
    int Limit = 50) : IQuery<Result<ConsumptionReportDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:analytics:read";
}

public sealed class GetConsumptionReportQueryValidator : AbstractValidator<GetConsumptionReportQuery>
{
    public GetConsumptionReportQueryValidator()
    {
        RuleFor(x => x.ToDate)
            .GreaterThanOrEqualTo(x => x.FromDate!.Value)
            .When(x => x.FromDate is not null && x.ToDate is not null)
            .WithMessage("The end of the period cannot precede its start.");
    }
}

public sealed class GetConsumptionReportQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetConsumptionReportQuery, Result<ConsumptionReportDto>>
{
    public async Task<Result<ConsumptionReportDto>> Handle(
        GetConsumptionReportQuery request, CancellationToken cancellationToken)
    {
        var to = request.ToDate ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var from = request.FromDate ?? to.AddDays(-30);
        var window = new DateWindow(from, to);

        var dispensed = await dbContext.DispenseLines.AsNoTracking()
            .Select(l => new
            {
                l.MedicationConceptId,
                l.Quantity,
                Dispense = dbContext.Dispenses.Where(d => d.Id == l.DispenseId)
                    .Select(d => new { d.PatientId, d.PharmacyLocationId, d.FinalizedAt, d.Status })
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var lines = dispensed
            .Where(l => l.Dispense is not null
                        && l.Dispense.Status.IsDispensed()
                        && l.Dispense.FinalizedAt is { } finalizedAt
                        && window.Contains(finalizedAt)
                        && (request.PharmacyLocationId == null
                            || l.Dispense.PharmacyLocationId == request.PharmacyLocationId))
            .ToList();

        // Returns and waste are read from the return lines, keyed back to the dispense line, which is
        // what makes "how much of what we issued came back" answerable at all (spec §28, §46.3).
        var returnLines = await dbContext.PharmacyReturnLines.AsNoTracking()
            .Select(l => new
            {
                l.DispenseLineId,
                l.Quantity,
                l.Disposition,
                MedicationConceptId = dbContext.DispenseLines.Where(d => d.Id == l.DispenseLineId)
                    .Select(d => d.MedicationConceptId).FirstOrDefault(),
                ReturnedAt = dbContext.PharmacyReturns.Where(r => r.Id == l.PharmacyReturnId)
                    .Select(r => (DateTimeOffset?)r.ReturnedAt).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var returns = returnLines
            .Where(l => l.ReturnedAt is { } returnedAt && window.Contains(returnedAt))
            .ToList();

        var conceptIds = lines.Select(l => l.MedicationConceptId)
            .Concat(returns.Select(r => r.MedicationConceptId))
            .Distinct()
            .ToList();

        if (conceptIds.Count == 0)
            return Result.Success(new ConsumptionReportDto(from, to, 0m, 0m, 0m, []));

        var concepts = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => conceptIds.Contains(c.Id) && (!request.ControlledOnly || c.IsControlled))
            .Select(c => new { c.Id, c.Code, c.GenericNameEn, c.StrengthDisplay, c.IsControlled, c.IsHighAlert })
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var rows = concepts.Values
            .Select(concept =>
            {
                var conceptLines = lines.Where(l => l.MedicationConceptId == concept.Id).ToList();
                var conceptReturns = returns.Where(r => r.MedicationConceptId == concept.Id).ToList();

                var quantityDispensed = conceptLines.Sum(l => l.Quantity);
                var quantityReturned = conceptReturns
                    .Where(r => r.Disposition is ReturnDisposition.Restock)
                    .Sum(r => r.Quantity);
                var quantityWasted = conceptReturns
                    .Where(r => r.Disposition is ReturnDisposition.Waste)
                    .Sum(r => r.Quantity);

                return new ConsumptionRowDto(
                    concept.Id,
                    concept.StrengthDisplay is null
                        ? concept.GenericNameEn
                        : $"{concept.GenericNameEn} {concept.StrengthDisplay}",
                    concept.Code,
                    quantityDispensed,
                    quantityReturned,
                    quantityWasted,
                    quantityDispensed - quantityReturned,
                    conceptLines.Count,
                    conceptLines.Select(l => l.Dispense!.PatientId).Distinct().Count(),
                    concept.IsControlled,
                    concept.IsHighAlert);
            })
            .OrderByDescending(r => r.NetQuantity)
            .Take(Math.Clamp(request.Limit, 1, 500))
            .ToList();

        return Result.Success(new ConsumptionReportDto(
            from,
            to,
            rows.Sum(r => r.QuantityDispensed),
            rows.Sum(r => r.QuantityReturned),
            rows.Sum(r => r.QuantityWasted),
            rows));
    }
}

// ---- Turnaround ---------------------------------------------------------------------------------

public sealed record GetTurnaroundReportQuery(
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    Guid? PharmacyLocationId = null,
    int TargetMinutes = 60) : IQuery<Result<TurnaroundReportDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:analytics:read";
}

public sealed class GetTurnaroundReportQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetTurnaroundReportQuery, Result<TurnaroundReportDto>>
{
    public async Task<Result<TurnaroundReportDto>> Handle(
        GetTurnaroundReportQuery request, CancellationToken cancellationToken)
    {
        var to = request.ToDate ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var from = request.FromDate ?? to.AddDays(-30);
        var window = new DateWindow(from, to);
        var target = Math.Clamp(request.TargetMinutes, 1, 1440);

        var orders = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => request.PharmacyLocationId == null || o.PharmacyLocationId == request.PharmacyLocationId)
            .Select(o => new { o.Id, o.ReceivedAt })
            .ToListAsync(cancellationToken);

        var received = orders.Where(o => window.Contains(o.ReceivedAt)).ToList();

        if (received.Count == 0)
            return Result.Success(new TurnaroundReportDto(from, to, 0, 0, 0, null, null, null, null, 0, target));

        var orderIds = received.Select(o => o.Id).ToList();
        var receivedAtById = received.ToDictionary(o => o.Id, o => o.ReceivedAt);

        // First verification and first finalized dispense per order: a later re-verification of an
        // amended order is a new clock, not part of this one's turnaround.
        var verifications = await dbContext.PharmacyVerifications.AsNoTracking()
            .Where(v => orderIds.Contains(v.PharmacyOrderId))
            .Select(v => new { v.PharmacyOrderId, v.VerifiedAt })
            .ToListAsync(cancellationToken);

        var firstVerified = verifications
            .GroupBy(v => v.PharmacyOrderId)
            .ToDictionary(g => g.Key, g => g.Min(v => v.VerifiedAt));

        var dispenses = await dbContext.Dispenses.AsNoTracking()
            .Where(d => orderIds.Contains(d.PharmacyOrderId)
                        && (d.Status == DispenseStatus.Finalized || d.Status == DispenseStatus.PartiallyFinalized))
            .Select(d => new { d.PharmacyOrderId, d.FinalizedAt })
            .ToListAsync(cancellationToken);

        var firstDispensed = dispenses
            .Where(d => d.FinalizedAt is not null)
            .GroupBy(d => d.PharmacyOrderId)
            .ToDictionary(g => g.Key, g => g.Min(d => d.FinalizedAt!.Value));

        var verificationMinutes = firstVerified
            .Select(pair => (decimal)(pair.Value - receivedAtById[pair.Key]).TotalMinutes)
            .Where(minutes => minutes >= 0)
            .ToList();

        var dispenseMinutes = firstDispensed
            .Select(pair => (decimal)(pair.Value - receivedAtById[pair.Key]).TotalMinutes)
            .Where(minutes => minutes >= 0)
            .ToList();

        return Result.Success(new TurnaroundReportDto(
            from,
            to,
            received.Count,
            firstVerified.Count,
            firstDispensed.Count,
            Average(verificationMinutes),
            Median(verificationMinutes),
            Average(dispenseMinutes),
            Median(dispenseMinutes),
            verificationMinutes.Count(m => m <= target),
            target));
    }

    private static decimal? Average(List<decimal> values) =>
        values.Count == 0 ? null : decimal.Round(values.Average(), 1);

    /// <summary>
    /// The middle value, which is what a turnaround target is actually judged against: a handful of
    /// orders stuck behind a clarification will drag a mean somewhere no individual order ever was.
    /// </summary>
    private static decimal? Median(List<decimal> values)
    {
        if (values.Count == 0)
            return null;

        var sorted = values.OrderBy(v => v).ToList();
        var middle = sorted.Count / 2;

        var median = sorted.Count % 2 == 1
            ? sorted[middle]
            : (sorted[middle - 1] + sorted[middle]) / 2m;

        return decimal.Round(median, 1);
    }
}

// ---- Workload -----------------------------------------------------------------------------------

public sealed record GetWorkloadReportQuery(
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    bool ByStaff = false,
    Guid? PharmacyLocationId = null,
    Guid? UserId = null) : IQuery<Result<IReadOnlyList<WorkloadRowDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:analytics:read";
}

/// <summary>
/// Who did how much, by location or by person (spec §46.4). Grouped by location by default: a
/// per-person breakdown is a management view, and the caller has to ask for it explicitly rather than
/// receiving it as the accidental default of a workload screen.
/// </summary>
public sealed class GetWorkloadReportQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetWorkloadReportQuery, Result<IReadOnlyList<WorkloadRowDto>>>
{
    public async Task<Result<IReadOnlyList<WorkloadRowDto>>> Handle(
        GetWorkloadReportQuery request, CancellationToken cancellationToken)
    {
        var to = request.ToDate ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var from = request.FromDate ?? to.AddDays(-30);
        var window = new DateWindow(from, to);

        var verifications = await dbContext.PharmacyVerifications.AsNoTracking()
            .Select(v => new
            {
                v.PharmacistUserId,
                v.VerifiedAt,
                LocationId = dbContext.PharmacyOrders.Where(o => o.Id == v.PharmacyOrderId)
                    .Select(o => o.PharmacyLocationId).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var dispenses = await dbContext.Dispenses.AsNoTracking()
            .Where(d => d.Status == DispenseStatus.Finalized || d.Status == DispenseStatus.PartiallyFinalized)
            .Select(d => new { d.DispensedByUserId, d.PharmacyLocationId, d.FinalizedAt })
            .ToListAsync(cancellationToken);

        var interventions = await dbContext.ClinicalPharmacyInterventions.AsNoTracking()
            .Select(i => new { i.PharmacistUserId, i.RaisedAt })
            .ToListAsync(cancellationToken);

        var preparations = await dbContext.CompoundedPreparations.AsNoTracking()
            .Select(p => new { p.PreparedByUserId, p.PharmacyLocationId, p.PreparedAt })
            .ToListAsync(cancellationToken);

        var verificationsInWindow = verifications
            .Where(v => window.Contains(v.VerifiedAt))
            .Where(v => request.PharmacyLocationId == null || v.LocationId == request.PharmacyLocationId)
            .Where(v => request.UserId == null || v.PharmacistUserId == request.UserId)
            .ToList();

        var dispensesInWindow = dispenses
            .Where(d => d.FinalizedAt is { } finalizedAt && window.Contains(finalizedAt))
            .Where(d => request.PharmacyLocationId == null || d.PharmacyLocationId == request.PharmacyLocationId)
            .Where(d => request.UserId == null || d.DispensedByUserId == request.UserId)
            .ToList();

        // An intervention carries no location of its own, so a location filter cannot include it
        // without inventing an attribution. It is dropped rather than guessed at: a count that
        // silently means "everywhere" inside a report the reader has scoped to one pharmacy is
        // worse than an absent one (spec §46.4).
        var interventionsInWindow = interventions
            .Where(i => window.Contains(i.RaisedAt))
            .Where(i => request.PharmacyLocationId == null)
            .Where(i => request.UserId == null || i.PharmacistUserId == request.UserId)
            .ToList();

        var preparationsInWindow = preparations
            .Where(p => window.Contains(p.PreparedAt))
            .Where(p => request.PharmacyLocationId == null || p.PharmacyLocationId == request.PharmacyLocationId)
            .Where(p => request.UserId == null || p.PreparedByUserId == request.UserId)
            .ToList();

        var rows = request.ByStaff
            ? await ByStaffAsync(
                verificationsInWindow.Select(v => v.PharmacistUserId),
                dispensesInWindow.Select(d => d.DispensedByUserId),
                interventionsInWindow.Select(i => i.PharmacistUserId),
                preparationsInWindow.Select(p => p.PreparedByUserId),
                cancellationToken)
            : await ByLocationAsync(
                verificationsInWindow.Select(v => v.LocationId),
                dispensesInWindow.Select(d => (Guid?)d.PharmacyLocationId),
                preparationsInWindow.Select(p => (Guid?)p.PharmacyLocationId),
                interventionsInWindow.Count,
                cancellationToken);

        return Result.Success<IReadOnlyList<WorkloadRowDto>>(rows);
    }

    private async Task<List<WorkloadRowDto>> ByStaffAsync(
        IEnumerable<Guid> verifiers,
        IEnumerable<Guid> dispensers,
        IEnumerable<Guid> interveners,
        IEnumerable<Guid> preparers,
        CancellationToken cancellationToken)
    {
        var verifierCounts = verifiers.GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());
        var dispenserCounts = dispensers.GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());
        var intervenerCounts = interveners.GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());
        var preparerCounts = preparers.GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());

        var userIds = verifierCounts.Keys
            .Concat(dispenserCounts.Keys)
            .Concat(intervenerCounts.Keys)
            .Concat(preparerCounts.Keys)
            .Distinct()
            .ToList();

        if (userIds.Count == 0)
            return [];

        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Name.FirstName, u.Name.LastName })
            .ToDictionaryAsync(u => u.Id, u => $"{u.FirstName} {u.LastName}", cancellationToken);

        return userIds
            .Select(id => new WorkloadRowDto(
                null,
                string.Empty,
                id,
                users.GetValueOrDefault(id, string.Empty),
                verifierCounts.GetValueOrDefault(id),
                dispenserCounts.GetValueOrDefault(id),
                intervenerCounts.GetValueOrDefault(id),
                preparerCounts.GetValueOrDefault(id)))
            .OrderByDescending(r => r.VerificationCount + r.DispenseCount + r.PreparationCount)
            .ToList();
    }

    private async Task<List<WorkloadRowDto>> ByLocationAsync(
        IEnumerable<Guid?> verificationLocations,
        IEnumerable<Guid?> dispenseLocations,
        IEnumerable<Guid?> preparationLocations,
        int interventionCount,
        CancellationToken cancellationToken)
    {
        var verificationCounts = verificationLocations.Where(id => id is not null)
            .GroupBy(id => id!.Value).ToDictionary(g => g.Key, g => g.Count());
        var dispenseCounts = dispenseLocations.Where(id => id is not null)
            .GroupBy(id => id!.Value).ToDictionary(g => g.Key, g => g.Count());
        var preparationCounts = preparationLocations.Where(id => id is not null)
            .GroupBy(id => id!.Value).ToDictionary(g => g.Key, g => g.Count());

        var locationIds = verificationCounts.Keys
            .Concat(dispenseCounts.Keys)
            .Concat(preparationCounts.Keys)
            .Distinct()
            .ToList();

        if (locationIds.Count == 0)
            return [];

        var locations = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => locationIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, l => l.NameEn, cancellationToken);

        // Interventions carry no location -- they are raised against a patient, not a counter -- so the
        // period total is reported once on the first row rather than divided up on a guess.
        var rows = locationIds
            .Select(id => new WorkloadRowDto(
                id,
                locations.GetValueOrDefault(id, string.Empty),
                null,
                string.Empty,
                verificationCounts.GetValueOrDefault(id),
                dispenseCounts.GetValueOrDefault(id),
                0,
                preparationCounts.GetValueOrDefault(id)))
            .OrderByDescending(r => r.VerificationCount + r.DispenseCount + r.PreparationCount)
            .ToList();

        return [rows[0] with { InterventionCount = interventionCount }, .. rows.Skip(1)];
    }
}
