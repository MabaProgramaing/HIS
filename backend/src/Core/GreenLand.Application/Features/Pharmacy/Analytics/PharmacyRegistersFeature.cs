using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Analytics;

// ---- The two standard registers §46.4 named and nothing answered (HIS-100) ----------------------
//
// Both are "what left, line by line, over a period": the dispense register and the disposal one.
// Neither is a dashboard — nobody reads these to decide what to do next. They are read when an
// inspector asks what happened in March, which is why they are flat, filterable and exportable
// rather than aggregated.

/// <summary>One dispensed line, as a register reads it (spec §46.4).</summary>
public sealed record DispenseRegisterRowDto(
    Guid DispenseId,
    string Number,
    DateTimeOffset? DispensedAt,
    Guid PatientId,
    string PatientName,
    string? Mrn,
    Guid PharmacyLocationId,
    string? LocationName,
    string MedicationName,
    string? LotNumber,
    DateOnly? ExpiryDate,
    decimal Quantity,
    bool IsControlled,
    bool IsHighAlert,
    bool IsSubstitution,
    string Status,
    string? DispensedByName);

public sealed record DispenseRegisterDto(
    DateOnly FromDate,
    DateOnly ToDate,
    int LineCount,
    decimal TotalQuantity,
    int ControlledLineCount,
    IReadOnlyList<DispenseRegisterRowDto> Rows);

/// <param name="ControlledOnly">The narcotic register: the same report narrowed to controlled lines (spec §46.4).</param>
public sealed record DispenseRegisterQuery(
    DateOnly FromDate,
    DateOnly ToDate,
    Guid? PharmacyLocationId = null,
    bool ControlledOnly = false,
    int Limit = 1000) : IQuery<Result<DispenseRegisterDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:dispensing:read";
}

public sealed class DispenseRegisterQueryValidator : AbstractValidator<DispenseRegisterQuery>
{
    public DispenseRegisterQueryValidator()
    {
        RuleFor(x => x.ToDate).GreaterThanOrEqualTo(x => x.FromDate);
        RuleFor(x => x.Limit).InclusiveBetween(1, 10000);
    }
}

public sealed class DispenseRegisterQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<DispenseRegisterQuery, Result<DispenseRegisterDto>>
{
    public async Task<Result<DispenseRegisterDto>> Handle(
        DispenseRegisterQuery request, CancellationToken cancellationToken)
    {
        var from = request.FromDate.ToDateTime(TimeOnly.MinValue);
        var to = request.ToDate.ToDateTime(TimeOnly.MaxValue);

        // One pass over the lines with their dispense, patient, location and concept flags beside
        // them. Windowed after materialising: SQLite cannot compare a DateTimeOffset, and the
        // register is read a month at a time rather than over the whole history.
        var rows = await dbContext.DispenseLines.AsNoTracking()
            .Select(l => new
            {
                Line = l,
                Dispense = dbContext.Dispenses.Where(d => d.Id == l.DispenseId)
                    .Select(d => new
                    {
                        d.Id,
                        d.Number,
                        d.FinalizedAt,
                        d.PatientId,
                        d.PharmacyLocationId,
                        d.Status,
                        d.DispensedByUserId,
                    })
                    .FirstOrDefault(),
                MedicationName = dbContext.MedicationConcepts.Where(c => c.Id == l.MedicationConceptId)
                    .Select(c => c.GenericNameEn).FirstOrDefault(),
                IsControlled = dbContext.MedicationConcepts.Where(c => c.Id == l.MedicationConceptId)
                    .Select(c => c.IsControlled).FirstOrDefault(),
                IsHighAlert = dbContext.MedicationConcepts.Where(c => c.Id == l.MedicationConceptId)
                    .Select(c => c.IsHighAlert).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var windowed = rows
            .Where(r => r.Dispense is not null)
            .Where(r => r.Dispense!.FinalizedAt is { } at && at.UtcDateTime >= from && at.UtcDateTime <= to)
            .Where(r => request.PharmacyLocationId is not { } location || r.Dispense!.PharmacyLocationId == location)
            .Where(r => !request.ControlledOnly || r.IsControlled)
            .ToList();

        var patientIds = windowed.Select(r => r.Dispense!.PatientId).Distinct().ToList();

        var patients = patientIds.Count == 0
            ? []
            : await dbContext.Patients.AsNoTracking()
                .Where(p => patientIds.Contains(p.Id))
                .Select(p => new { p.Id, p.Mrn, Name = p.Name.FirstName + " " + p.Name.LastName })
                .ToDictionaryAsync(p => p.Id, p => new { p.Mrn, p.Name }, cancellationToken);

        var locationIds = windowed.Select(r => r.Dispense!.PharmacyLocationId).Distinct().ToList();

        var locations = locationIds.Count == 0
            ? []
            : await dbContext.PharmacyLocations.AsNoTracking()
                .Where(l => locationIds.Contains(l.Id))
                .ToDictionaryAsync(l => l.Id, l => l.NameEn, cancellationToken);

        var userIds = windowed.Select(r => r.Dispense!.DispensedByUserId).Distinct().ToList();

        var users = userIds.Count == 0
            ? []
            : await dbContext.AppUsers.AsNoTracking()
                .Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.Name.FirstName + " " + u.Name.LastName, cancellationToken);

        var items = windowed
            .OrderByDescending(r => r.Dispense!.FinalizedAt)
            .Take(request.Limit)
            .Select(r =>
            {
                var dispense = r.Dispense!;
                var patient = patients.GetValueOrDefault(dispense.PatientId);

                return new DispenseRegisterRowDto(
                    dispense.Id,
                    dispense.Number,
                    dispense.FinalizedAt,
                    dispense.PatientId,
                    patient?.Name ?? string.Empty,
                    patient?.Mrn,
                    dispense.PharmacyLocationId,
                    locations.GetValueOrDefault(dispense.PharmacyLocationId),
                    r.MedicationName ?? string.Empty,
                    r.Line.LotNumber,
                    r.Line.ExpiryDate,
                    r.Line.Quantity,
                    r.IsControlled,
                    r.IsHighAlert,
                    r.Line.IsSubstitution,
                    dispense.Status.ToString(),
                    users.GetValueOrDefault(dispense.DispensedByUserId));
            })
            .ToList();

        return Result.Success(new DispenseRegisterDto(
            request.FromDate,
            request.ToDate,
            windowed.Count,
            windowed.Sum(r => r.Line.Quantity),
            windowed.Count(r => r.IsControlled),
            items));
    }
}

// ---- Returns, waste and destruction -----------------------------------------------------------

/// <summary>How a quantity left pharmacy's hands other than into a patient (spec §46.4).</summary>
public enum DisposalKind
{
    /// <summary>Came back and went onto the shelf.</summary>
    ReturnedToStock = 1,

    /// <summary>Came back and could not be reused.</summary>
    ReturnedAndWasted = 2,

    /// <summary>A controlled drug destroyed under witness (spec §39; HIS-090).</summary>
    ControlledDestruction = 3,
}

public sealed record DisposalRowDto(
    DisposalKind Kind,
    DateTimeOffset OccurredAt,
    string? Reference,
    Guid? PharmacyLocationId,
    string? LocationName,
    string MedicationName,
    decimal Quantity,
    bool IsControlled,
    string? ReasonName,
    string? RecordedByName);

public sealed record DisposalReportDto(
    DateOnly FromDate,
    DateOnly ToDate,
    decimal ReturnedToStockQuantity,
    decimal WastedQuantity,
    decimal DestroyedQuantity,
    /// <summary>
    /// What came back and could not be reused, over everything that came back. The number a
    /// pharmacy manager is actually asked about; null when nothing came back at all.
    /// </summary>
    decimal? WasteRateOfReturns,
    IReadOnlyList<DisposalRowDto> Rows);

public sealed record DisposalReportQuery(
    DateOnly FromDate,
    DateOnly ToDate,
    Guid? PharmacyLocationId = null,
    int Limit = 1000) : IQuery<Result<DisposalReportDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:returns:read";
}

public sealed class DisposalReportQueryValidator : AbstractValidator<DisposalReportQuery>
{
    public DisposalReportQueryValidator()
    {
        RuleFor(x => x.ToDate).GreaterThanOrEqualTo(x => x.FromDate);
        RuleFor(x => x.Limit).InclusiveBetween(1, 10000);
    }
}

public sealed class DisposalReportQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<DisposalReportQuery, Result<DisposalReportDto>>
{
    public async Task<Result<DisposalReportDto>> Handle(
        DisposalReportQuery request, CancellationToken cancellationToken)
    {
        var from = request.FromDate.ToDateTime(TimeOnly.MinValue);
        var to = request.ToDate.ToDateTime(TimeOnly.MaxValue);

        // Returns carry their own disposition, which is what separates "back on the shelf" from
        // "came back and was thrown away" — netting those two together is how a waste figure
        // disappears (spec §28; HIS-093).
        var returnLines = await dbContext.PharmacyReturnLines.AsNoTracking()
            .Select(l => new
            {
                Line = l,
                Return = dbContext.PharmacyReturns.Where(r => r.Id == l.PharmacyReturnId)
                    .Select(r => new { r.Id, r.Number, r.ReturnedAt, r.PharmacyLocationId, r.ReturnedByUserId })
                    .FirstOrDefault(),
                MedicationName = dbContext.MedicationConcepts.Where(c => c.Id == l.MedicationConceptId)
                    .Select(c => c.GenericNameEn).FirstOrDefault(),
                IsControlled = dbContext.MedicationConcepts.Where(c => c.Id == l.MedicationConceptId)
                    .Select(c => c.IsControlled).FirstOrDefault(),
                ReasonName = l.DispositionReasonItemId == null
                    ? null
                    : dbContext.ClinicalCatalogItems.Where(i => i.Id == l.DispositionReasonItemId).Select(i => i.NameEn).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var destructions = await dbContext.ControlledDestructions.AsNoTracking()
            .Select(d => new
            {
                Destruction = d,
                MedicationName = dbContext.MedicationConcepts.Where(c => c.Id == d.MedicationConceptId)
                    .Select(c => c.GenericNameEn).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var windowedReturns = returnLines
            .Where(r => r.Return is not null)
            .Where(r => r.Return!.ReturnedAt.UtcDateTime >= from && r.Return.ReturnedAt.UtcDateTime <= to)
            .Where(r => request.PharmacyLocationId is not { } location || r.Return!.PharmacyLocationId == location)
            .ToList();

        var windowedDestructions = destructions
            .Where(d => d.Destruction.DestroyedAt is { } at && at.UtcDateTime >= from && at.UtcDateTime <= to)
            .Where(d => request.PharmacyLocationId is not { } location || d.Destruction.PharmacyLocationId == location)
            .ToList();

        var locationIds = windowedReturns.Select(r => r.Return!.PharmacyLocationId)
            .Concat(windowedDestructions.Select(d => d.Destruction.PharmacyLocationId))
            .Distinct()
            .ToList();

        var locations = locationIds.Count == 0
            ? []
            : await dbContext.PharmacyLocations.AsNoTracking()
                .Where(l => locationIds.Contains(l.Id))
                .ToDictionaryAsync(l => l.Id, l => l.NameEn, cancellationToken);

        var rows = windowedReturns
            .Select(r => new DisposalRowDto(
                r.Line.Disposition is ReturnDisposition.Restock ? DisposalKind.ReturnedToStock : DisposalKind.ReturnedAndWasted,
                r.Return!.ReturnedAt,
                r.Return.Number,
                r.Return.PharmacyLocationId,
                locations.GetValueOrDefault(r.Return.PharmacyLocationId),
                r.MedicationName ?? string.Empty,
                r.Line.Quantity,
                r.IsControlled,
                r.ReasonName,
                null))
            .Concat(windowedDestructions.Select(d => new DisposalRowDto(
                DisposalKind.ControlledDestruction,
                d.Destruction.DestroyedAt!.Value,
                d.Destruction.CertificateReference,
                d.Destruction.PharmacyLocationId,
                locations.GetValueOrDefault(d.Destruction.PharmacyLocationId),
                d.MedicationName ?? string.Empty,
                d.Destruction.Quantity,
                true,
                null,
                null)))
            .OrderByDescending(r => r.OccurredAt)
            .Take(request.Limit)
            .ToList();

        var restocked = windowedReturns
            .Where(r => r.Line.Disposition is ReturnDisposition.Restock)
            .Sum(r => r.Line.Quantity);

        var wasted = windowedReturns
            .Where(r => r.Line.Disposition is not ReturnDisposition.Restock)
            .Sum(r => r.Line.Quantity);

        var returnedTotal = restocked + wasted;

        return Result.Success(new DisposalReportDto(
            request.FromDate,
            request.ToDate,
            restocked,
            wasted,
            windowedDestructions.Sum(d => d.Destruction.Quantity),
            returnedTotal == 0 ? null : decimal.Round(wasted * 100m / returnedTotal, 1),
            rows));
    }
}
