using System.Globalization;
using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Dispensing;

// ---- Unit-dose cycle fill (spec §25, §12; HIS-054) -----------------------------------------------
//
// Partial fills existed; what did not was the fill-window helper: "what does ward W need in the next
// N hours?" The answer is in the eMAR schedule the fulfilment view already reads. The proposal lists
// every dispensable inpatient order on the ward with its doses due in the window, less what the ward
// already holds; the execution creates one partial fill per accepted line through the existing
// FinalizeDispense path (so stock issues, lot rules and the order's dispensed quantity stay exactly
// as they are) under one manifest, and hands the batch over as one delivery.

/// <param name="DosesDue">Scheduled administrations in the window.</param>
/// <param name="OnWard">Units delivered to the ward and not yet given (delivered dispenses less given doses less returns), never negative.</param>
/// <param name="ProposedQuantity">Doses due less what is on the ward; zero when the ward already holds enough.</param>
/// <param name="ExclusionReason">Why this line will not be filled by the cycle: controlled or high-alert (the double-check path), no product, no stock.</param>
public sealed record CycleFillLineDto(
    Guid PharmacyOrderId,
    Guid PatientId,
    string PatientName,
    string? PatientMrn,
    string? BedCode,
    string MedicationDisplay,
    Guid MedicationConceptId,
    Guid? MedicationProductId,
    string? ProductName,
    Guid? StockLotId,
    string? LotNumber,
    decimal? AvailableQuantity,
    int DosesDue,
    DateTimeOffset? FirstDueAt,
    decimal OnWard,
    decimal ProposedQuantity,
    bool IsExcluded,
    string? ExclusionReason);

public sealed record CycleFillProposalDto(
    Guid WardId,
    string WardName,
    Guid PharmacyLocationId,
    DateTimeOffset WindowStart,
    DateTimeOffset WindowEnd,
    string ManifestKey,
    IReadOnlyList<CycleFillLineDto> Lines);

/// <param name="PharmacyLocationId">The pharmacy the fills issue from; its warehouse is where the lots are looked up.</param>
public sealed record GetCycleFillProposalQuery(Guid WardId, Guid PharmacyLocationId, int WindowHours = 24)
    : IQuery<Result<CycleFillProposalDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:dispensing:read";
}

public static class CycleFillPlanner
{
    /// <summary>
    /// One unit per scheduled administration. A unit-dose cycle fill sends the ward one dose per
    /// due administration; the pharmacist adjusts the quantity on the proposal when a product's
    /// dispensing unit is not one dose.
    /// </summary>
    public const decimal UnitsPerDose = 1m;

    /// <summary>
    /// The batch's identity, from the ward and the window start rounded to the minute: the same
    /// proposal executed twice -- a double click, a retried request -- names the same manifest and
    /// finds its fills instead of making them again.
    /// </summary>
    public static string ManifestKey(Guid wardId, DateTimeOffset windowStart) =>
        $"CF-{wardId.ToString("N")[..8].ToUpperInvariant()}-{windowStart.UtcDateTime.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture)}";

    public static string ManifestNote(string manifestKey) => $"Cycle fill {manifestKey}";

    /// <summary>Doses due less what the ward holds, never below zero.</summary>
    public static decimal Proposed(int dosesDue, decimal onWard) =>
        Math.Max(0m, dosesDue * UnitsPerDose - Math.Max(onWard, 0m));

    /// <summary>What the ward holds: delivered dispensed units, less the doses given, less what came back.</summary>
    public static decimal OnWard(decimal deliveredQuantity, int givenDoses, decimal returnedQuantity) =>
        Math.Max(0m, deliveredQuantity - givenDoses * UnitsPerDose - returnedQuantity);
}

public sealed class GetCycleFillProposalQueryHandler(
    IApplicationDbContext dbContext, IInventoryStockGateway stockGateway, IDateTimeProvider clock)
    : IRequestHandler<GetCycleFillProposalQuery, Result<CycleFillProposalDto>>
{
    public async Task<Result<CycleFillProposalDto>> Handle(GetCycleFillProposalQuery request, CancellationToken cancellationToken)
    {
        if (request.WindowHours is < 1 or > 168)
            return Result.Failure<CycleFillProposalDto>(Error.Validation("CycleFill.Window", "The fill window must be between 1 and 168 hours."));

        var ward = await dbContext.Wards.AsNoTracking()
            .Where(w => w.Id == request.WardId)
            .Select(w => new { w.Id, w.NameEn })
            .FirstOrDefaultAsync(cancellationToken);

        if (ward is null)
            return Result.Failure<CycleFillProposalDto>(Error.NotFound("Ward.NotFound", "The ward does not exist."));

        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == request.PharmacyLocationId && l.IsActive)
            .Select(l => new { l.Id, l.WarehouseId })
            .FirstOrDefaultAsync(cancellationToken);

        if (location is null)
            return Result.Failure<CycleFillProposalDto>(Error.Validation("Dispense.InvalidLocation", "The selected pharmacy location is not active."));

        var now = clock.UtcNow;
        var windowStart = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, now.Offset);
        var windowEnd = windowStart.AddHours(request.WindowHours);
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        // Who is on the ward: the active admissions, with their bed.
        var admissions = await dbContext.Admissions.AsNoTracking()
            .Where(a => a.WardId == ward.Id && a.Status == AdmissionStatus.Active)
            .Select(a => new { a.PatientId, a.BedId })
            .ToListAsync(cancellationToken);

        if (admissions.Count == 0)
            return Result.Success(new CycleFillProposalDto(ward.Id, ward.NameEn, location.Id, windowStart, windowEnd, CycleFillPlanner.ManifestKey(ward.Id, windowStart), []));

        var patientIds = admissions.Select(a => a.PatientId).Distinct().ToList();
        var bedIds = admissions.Select(a => a.BedId).Distinct().ToList();

        var beds = await dbContext.Beds.AsNoTracking()
            .Where(b => bedIds.Contains(b.Id))
            .Select(b => new { b.Id, b.Code })
            .ToDictionaryAsync(b => b.Id, b => b.Code, cancellationToken);

        var patients = await dbContext.Patients.AsNoTracking()
            .Where(p => patientIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Mrn, p.Name.FirstName, p.Name.LastName })
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        // Every order that could be dispensed against, for those patients.
        var dispensable = new[]
        {
            PharmacyOrderStatus.ReadyForPreparation, PharmacyOrderStatus.Prepared,
            PharmacyOrderStatus.ReadyForPickup, PharmacyOrderStatus.PartiallyDispensed,
        };

        var orders = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => patientIds.Contains(o.PatientId) && dispensable.Contains(o.Status) && o.MedicationConceptId != null)
            .Select(o => new { o.Id, o.PatientId, o.MedicationOrderId, o.MedicationDisplay, ConceptId = o.MedicationConceptId!.Value })
            .ToListAsync(cancellationToken);

        if (orders.Count == 0)
            return Result.Success(new CycleFillProposalDto(ward.Id, ward.NameEn, location.Id, windowStart, windowEnd, CycleFillPlanner.ManifestKey(ward.Id, windowStart), []));

        var orderIds = orders.Select(o => o.Id).ToList();
        var medicationOrderIds = orders.Select(o => o.MedicationOrderId).Distinct().ToList();
        var conceptIds = orders.Select(o => o.ConceptId).Distinct().ToList();

        // The MAR, materialised then windowed: SQLite cannot compare a DateTimeOffset in SQL.
        var administrations = await dbContext.MedicationAdministrations.AsNoTracking()
            .Where(a => medicationOrderIds.Contains(a.MedicationOrderId)
                        && (a.Status == MedicationAdministrationStatus.Scheduled || a.Status == MedicationAdministrationStatus.Given))
            .Select(a => new { a.MedicationOrderId, a.Status, a.ScheduledAt })
            .ToListAsync(cancellationToken);

        var deliveredByOrder = await dbContext.DispenseLines.AsNoTracking()
            .Where(l => dbContext.Dispenses.Any(d => d.Id == l.DispenseId
                                                     && orderIds.Contains(d.PharmacyOrderId)
                                                     && d.DeliveredAt != null
                                                     && (d.Status == DispenseStatus.Finalized || d.Status == DispenseStatus.PartiallyFinalized)))
            .Select(l => new { OrderId = dbContext.Dispenses.Where(d => d.Id == l.DispenseId).Select(d => d.PharmacyOrderId).First(), l.Quantity })
            .GroupBy(x => x.OrderId)
            .Select(g => new { OrderId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .ToDictionaryAsync(x => x.OrderId, x => x.Quantity, cancellationToken);

        var returnedByOrder = await dbContext.PharmacyReturnLines.AsNoTracking()
            .Where(l => dbContext.PharmacyReturns.Any(r => r.Id == l.PharmacyReturnId && orderIds.Contains(r.PharmacyOrderId)))
            .Select(l => new { OrderId = dbContext.PharmacyReturns.Where(r => r.Id == l.PharmacyReturnId).Select(r => r.PharmacyOrderId).First(), l.Quantity })
            .GroupBy(x => x.OrderId)
            .Select(g => new { OrderId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .ToDictionaryAsync(x => x.OrderId, x => x.Quantity, cancellationToken);

        var concepts = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => conceptIds.Contains(c.Id))
            .Select(c => new { c.Id, c.IsControlled, c.IsHighAlert })
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        // The product to fill with: the preferred active product of the concept, then any.
        var products = (await dbContext.MedicationProducts.AsNoTracking()
                .Where(p => conceptIds.Contains(p.MedicationConceptId) && p.IsActive)
                .Select(p => new { p.Id, p.MedicationConceptId, p.BrandNameEn, p.InventoryItemId, p.IsPreferred })
                .ToListAsync(cancellationToken))
            .GroupBy(p => p.MedicationConceptId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(p => p.IsPreferred).ThenBy(p => p.BrandNameEn).First());

        var lines = new List<CycleFillLineDto>();

        foreach (var order in orders)
        {
            var due = administrations
                .Where(a => a.MedicationOrderId == order.MedicationOrderId
                            && a.Status == MedicationAdministrationStatus.Scheduled
                            && a.ScheduledAt >= windowStart && a.ScheduledAt < windowEnd)
                .OrderBy(a => a.ScheduledAt)
                .ToList();

            if (due.Count == 0)
                continue;

            var given = administrations.Count(a => a.MedicationOrderId == order.MedicationOrderId && a.Status == MedicationAdministrationStatus.Given);
            var onWard = CycleFillPlanner.OnWard(deliveredByOrder.GetValueOrDefault(order.Id), given, returnedByOrder.GetValueOrDefault(order.Id));
            var proposed = CycleFillPlanner.Proposed(due.Count, onWard);

            var patient = patients.GetValueOrDefault(order.PatientId);
            var bed = admissions.FirstOrDefault(a => a.PatientId == order.PatientId) is { } admission ? beds.GetValueOrDefault(admission.BedId) : null;
            var concept = concepts.GetValueOrDefault(order.ConceptId);
            var product = products.GetValueOrDefault(order.ConceptId);

            string? exclusion = null;
            Guid? lotId = null;
            string? lotNumber = null;
            decimal? available = null;

            if (concept is { IsControlled: true })
                exclusion = "Controlled medication: filled through the double-check path, not the cycle.";
            else if (concept is { IsHighAlert: true })
                exclusion = "High-alert medication: filled through the double-check path, not the cycle.";
            else if (product is null)
                exclusion = "No active product for this medication.";
            else if (proposed > 0)
            {
                var lots = await stockGateway.GetEligibleLotsAsync(product.InventoryItemId, location.WarehouseId, today, cancellationToken);
                var fefo = lots.FirstOrDefault(); // FEFO order: the first eligible lot is the suggestion.
                available = lots.Sum(l => l.AvailableQuantity);
                lotId = fefo?.StockLotId;
                lotNumber = fefo?.LotNumber;

                if (available == 0m)
                    exclusion = "No eligible stock at the pharmacy.";
            }

            lines.Add(new CycleFillLineDto(
                order.Id,
                order.PatientId,
                patient is null ? string.Empty : $"{patient.FirstName} {patient.LastName}".Trim(),
                patient?.Mrn,
                bed,
                order.MedicationDisplay,
                order.ConceptId,
                product?.Id,
                product?.BrandNameEn,
                lotId,
                lotNumber,
                available,
                due.Count,
                due[0].ScheduledAt,
                onWard,
                exclusion is null ? proposed : 0m,
                exclusion is not null,
                exclusion));
        }

        var ordered = lines
            .OrderBy(l => l.IsExcluded)
            .ThenBy(l => l.BedCode)
            .ThenBy(l => l.PatientName)
            .ThenBy(l => l.MedicationDisplay)
            .ToList();

        return Result.Success(new CycleFillProposalDto(
            ward.Id, ward.NameEn, location.Id, windowStart, windowEnd, CycleFillPlanner.ManifestKey(ward.Id, windowStart), ordered));
    }
}

// ---- Execution -----------------------------------------------------------------------------------

public sealed record CycleFillLineInput(Guid PharmacyOrderId, Guid MedicationProductId, decimal Quantity, Guid? StockLotId = null);

public sealed record CycleFillManifestLineDto(
    Guid DispenseId,
    string DispenseNumber,
    Guid PharmacyOrderId,
    Guid PatientId,
    string PatientName,
    string? PatientMrn,
    string? BedCode,
    string MedicationDisplay,
    string ProductName,
    decimal Quantity,
    string? LotNumber);

/// <summary>The ward delivery manifest (spec §12): what left the pharmacy, for whom, under which fill.</summary>
public sealed record CycleFillManifestDto(
    string ManifestKey,
    Guid WardId,
    string WardName,
    Guid PharmacyLocationId,
    DateTimeOffset WindowStart,
    DateTimeOffset WindowEnd,
    DateTimeOffset FilledAt,
    Guid FilledByUserId,
    bool Delivered,
    bool Replayed,
    IReadOnlyList<CycleFillManifestLineDto> Lines);

/// <param name="WindowStart">The proposal's window start, which names the manifest; executing the same proposal again returns the fills it already made.</param>
/// <param name="ReceivedByUserId">The nurse taking the batch: when given, every fill is marked delivered to the ward in the same unit of work.</param>
public sealed record ExecuteCycleFillCommand(
    Guid WardId,
    Guid PharmacyLocationId,
    DateTimeOffset WindowStart,
    int WindowHours,
    IReadOnlyList<CycleFillLineInput> Lines,
    Guid? ReceivedByUserId = null,
    Guid? CheckedByUserId = null) : ICommand<Result<CycleFillManifestDto>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:dispensing:dispense";

    public string EntityName => "Dispense";

    public string? EntityId => CycleFillPlanner.ManifestKey(WardId, WindowStart);

    public string? Summary =>
        $"Cycle fill {CycleFillPlanner.ManifestKey(WardId, WindowStart)}: {Lines.Count} line(s) for ward {WardId}, {WindowHours} h window"
        + (ReceivedByUserId is null ? string.Empty : ", delivered to the ward");
}

public sealed class ExecuteCycleFillCommandValidator : AbstractValidator<ExecuteCycleFillCommand>
{
    public ExecuteCycleFillCommandValidator()
    {
        RuleFor(x => x.WardId).NotEmpty();
        RuleFor(x => x.PharmacyLocationId).NotEmpty();
        RuleFor(x => x.WindowHours).InclusiveBetween(1, 168);
        RuleFor(x => x.Lines).NotEmpty().WithMessage("A cycle fill needs at least one line.");
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.PharmacyOrderId).NotEmpty();
            line.RuleFor(l => l.MedicationProductId).NotEmpty();
            line.RuleFor(l => l.Quantity).GreaterThan(0);
        });
        RuleFor(x => x.Lines).Must(lines => lines.Select(l => l.PharmacyOrderId).Distinct().Count() == lines.Count)
            .WithMessage("Each order appears once in a cycle fill.");
    }
}

/// <summary>
/// One partial fill per line through the existing FinalizeDispense handler -- the stock issue, the
/// lot rules, the controlled-drug register and the order's dispensed quantity are that handler's and
/// stay there -- all inside the pipeline's one transaction: a refused line fails the batch and
/// nothing is committed. Controlled and high-alert medications are refused here as well as excluded
/// from the proposal; they keep the double-check path.
/// </summary>
public sealed class ExecuteCycleFillCommandHandler(
    IApplicationDbContext dbContext,
    IRequestHandler<FinalizeDispenseCommand, Result<Guid>> finalize,
    IRequestHandler<MarkDispenseDeliveredCommand, Result> deliver,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<ExecuteCycleFillCommand, Result<CycleFillManifestDto>>
{
    public async Task<Result<CycleFillManifestDto>> Handle(ExecuteCycleFillCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } pharmacistId)
            return Result.Failure<CycleFillManifestDto>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var ward = await dbContext.Wards.AsNoTracking()
            .Where(w => w.Id == request.WardId)
            .Select(w => new { w.Id, w.NameEn })
            .FirstOrDefaultAsync(cancellationToken);

        if (ward is null)
            return Result.Failure<CycleFillManifestDto>(Error.NotFound("Ward.NotFound", "The ward does not exist."));

        var manifestKey = CycleFillPlanner.ManifestKey(ward.Id, request.WindowStart);
        var note = CycleFillPlanner.ManifestNote(manifestKey);
        var windowEnd = request.WindowStart.AddHours(request.WindowHours);

        // Replay: the same proposal executed again finds its fills rather than making them twice.
        var existing = await dbContext.Dispenses.AsNoTracking()
            .Where(d => d.Notes == note)
            .Select(d => d.Id)
            .ToListAsync(cancellationToken);

        if (existing.Count > 0)
        {
            var replayed = await ManifestAsync(existing, cancellationToken);
            return Result.Success(new CycleFillManifestDto(
                manifestKey, ward.Id, ward.NameEn, request.PharmacyLocationId, request.WindowStart, windowEnd,
                clock.UtcNow, pharmacistId, replayed.All(l => l.Delivered), true, replayed.Select(l => l.Line).ToList()));
        }

        var conceptByOrder = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => request.Lines.Select(l => l.PharmacyOrderId).Contains(o.Id) && o.MedicationConceptId != null)
            .Select(o => new { o.Id, ConceptId = o.MedicationConceptId!.Value })
            .ToDictionaryAsync(o => o.Id, o => o.ConceptId, cancellationToken);

        var guarded = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => conceptByOrder.Values.Contains(c.Id) && (c.IsControlled || c.IsHighAlert))
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        var refused = request.Lines.Where(l => conceptByOrder.TryGetValue(l.PharmacyOrderId, out var c) && guarded.Contains(c)).ToList();

        if (refused.Count > 0)
        {
            return Result.Failure<CycleFillManifestDto>(Error.Conflict(
                "CycleFill.DoubleCheckRequired",
                $"{refused.Count} line(s) are controlled or high-alert medications and are filled through the double-check path, not the cycle."));
        }

        var dispenseIds = new List<Guid>();

        foreach (var line in request.Lines)
        {
            var result = await finalize.Handle(
                new FinalizeDispenseCommand(
                    line.PharmacyOrderId,
                    request.PharmacyLocationId,
                    [new DispenseLineInput(line.MedicationProductId, line.Quantity, line.StockLotId)],
                    request.CheckedByUserId,
                    note),
                cancellationToken);

            if (result.IsFailure)
            {
                return Result.Failure<CycleFillManifestDto>(Error.Conflict(
                    result.FirstError.Code,
                    $"Order {line.PharmacyOrderId}: {result.FirstError.Message} The cycle fill was not applied."));
            }

            dispenseIds.Add(result.Value);
        }

        if (request.ReceivedByUserId is { } receiver)
        {
            foreach (var dispenseId in dispenseIds)
            {
                var delivered = await deliver.Handle(new MarkDispenseDeliveredCommand(dispenseId, receiver, note), cancellationToken);

                if (delivered.IsFailure)
                    return Result.Failure<CycleFillManifestDto>(delivered.FirstError);
            }
        }

        var lines = await ManifestAsync(dispenseIds, cancellationToken);

        return Result.Success(new CycleFillManifestDto(
            manifestKey, ward.Id, ward.NameEn, request.PharmacyLocationId, request.WindowStart, windowEnd,
            clock.UtcNow, pharmacistId, request.ReceivedByUserId is not null, false, lines.Select(l => l.Line).ToList()));
    }

    private async Task<List<(CycleFillManifestLineDto Line, bool Delivered)>> ManifestAsync(List<Guid> dispenseIds, CancellationToken cancellationToken)
    {
        var dispenses = await dbContext.Dispenses.AsNoTracking()
            .Where(d => dispenseIds.Contains(d.Id))
            .Select(d => new
            {
                d.Id,
                d.Number,
                d.PharmacyOrderId,
                d.PatientId,
                Delivered = d.DeliveredAt != null,
                MedicationDisplay = dbContext.PharmacyOrders.Where(o => o.Id == d.PharmacyOrderId).Select(o => o.MedicationDisplay).First(),
                Patient = dbContext.Patients.Where(p => p.Id == d.PatientId).Select(p => new { p.Mrn, p.Name.FirstName, p.Name.LastName }).First(),
                Bed = dbContext.Admissions
                    .Where(a => a.PatientId == d.PatientId && a.Status == AdmissionStatus.Active)
                    .Select(a => dbContext.Beds.Where(b => b.Id == a.BedId).Select(b => b.Code).First())
                    .FirstOrDefault(),
                Lines = dbContext.DispenseLines.Where(l => l.DispenseId == d.Id)
                    .Select(l => new
                    {
                        l.Quantity,
                        l.LotNumber,
                        ProductName = dbContext.MedicationProducts.Where(p => p.Id == l.MedicationProductId).Select(p => p.BrandNameEn).First(),
                    })
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        return dispenses
            .OrderBy(d => d.Number)
            .Select(d => (
                new CycleFillManifestLineDto(
                    d.Id, d.Number, d.PharmacyOrderId, d.PatientId,
                    $"{d.Patient.FirstName} {d.Patient.LastName}".Trim(), d.Patient.Mrn, d.Bed, d.MedicationDisplay,
                    d.Lines.FirstOrDefault()?.ProductName ?? string.Empty,
                    d.Lines.Sum(l => l.Quantity),
                    d.Lines.FirstOrDefault()?.LotNumber),
                d.Delivered))
            .ToList();
    }
}
