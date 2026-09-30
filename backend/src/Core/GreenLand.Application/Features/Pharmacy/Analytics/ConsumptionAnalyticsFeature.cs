using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Analytics;

// ---- Consumption, cut the other four ways (spec §46.3; HIS-121) ----------------------------------
//
// HIS-100's GetConsumptionReportQuery already answers §46.3 per medication concept, and it is left
// exactly as it is. What was missing is the rest of the section: the same numbers grouped by
// product, location and department; fast and slow movers as a ranked view; recall exposure; and the
// drill from a figure to the rows behind it.
//
// Everything here reads through ONE reader, so a figure and its drill-through cannot disagree --
// which is the failure mode that makes an analytics screen worthless the first time somebody checks
// a total by hand. ConsumptionShapeTests asserts the per-medication grouping equals HIS-100's
// report, so the old figure and the new one are held together by a test rather than by hope.

/// <summary>Which way to cut consumption (spec §46.3).</summary>
public enum ConsumptionDimension
{
    Medication = 1,

    Product = 2,

    PharmacyLocation = 3,

    /// <summary>The clinical department of the encounter the dispense was made against.</summary>
    Department = 4,
}

// ---- DTOs -----------------------------------------------------------------------------------------

public sealed record ConsumptionGroupRowDto(
    Guid? GroupId,
    string GroupName,
    string? GroupCode,
    decimal QuantityDispensed,
    decimal QuantityReturned,
    decimal QuantityWasted,
    decimal NetQuantity,
    int DispenseCount,
    int PatientCount);

public sealed record ConsumptionByDimensionDto(
    ConsumptionDimension Dimension,
    DateOnly FromDate,
    DateOnly ToDate,
    decimal TotalDispensed,
    decimal TotalReturned,
    decimal TotalWasted,
    IReadOnlyList<ConsumptionGroupRowDto> Rows);

public sealed record MoverRowDto(
    int Rank,
    Guid MedicationConceptId,
    string MedicationName,
    string MedicationCode,
    decimal NetQuantity,
    int DispenseCount,
    decimal ShareOfTotal);

/// <summary>
/// Fast and slow movers (spec §46.3), as one ranked view rather than two reports.
///
/// <para>
/// <b>Only medicines that actually moved are ranked.</b> A medicine nobody dispensed this month is
/// not a slow mover, it is an absence — and filling the slow list with the entire catalogue's
/// untouched half would bury the ones that moved a little, which are the interesting case.
/// </para>
/// </summary>
public sealed record MoversDto(
    DateOnly FromDate,
    DateOnly ToDate,
    decimal TotalNetQuantity,
    int RankedCount,
    IReadOnlyList<MoverRowDto> Fastest,
    IReadOnlyList<MoverRowDto> Slowest);

public sealed record ConsumptionDrillRowDto(
    Guid DispenseId,
    string DispenseNumber,
    DateTimeOffset? FinalizedAt,
    Guid PatientId,
    string PatientName,
    string? PatientMrn,
    Guid MedicationConceptId,
    string MedicationName,
    Guid MedicationProductId,
    string ProductName,
    Guid PharmacyLocationId,
    string LocationName,
    string? DepartmentName,
    string? LotNumber,
    decimal Quantity);

public sealed record ConsumptionDrillDto(
    ConsumptionDimension Dimension,
    Guid? GroupId,
    DateOnly FromDate,
    DateOnly ToDate,
    decimal TotalQuantity,
    int LineCount,
    IReadOnlyList<ConsumptionDrillRowDto> Rows);

public sealed record StockOutRowDto(
    Guid PharmacyLocationId,
    string LocationName,
    Guid MedicationConceptId,
    string MedicationName,
    Guid MedicationProductId,
    DateTimeOffset DetectedAt,
    int OpenDays,
    int OpenDemandCount,
    decimal OpenDemandQuantity);

/// <summary>
/// Stock-outs the pharmacy is living with <b>right now</b> (spec §46.3; HIS-121).
///
/// <para>
/// <b>This is deliberately not stock-out <i>frequency</i>, and it cannot be.</b>
/// <see cref="PharmacyStockWorklistItem"/> keeps one row per location, item and kind, and
/// <c>Evaluate</c> reopens a resolved row by <b>overwriting</b> its <c>DetectedAt</c>. Episode
/// history is therefore not retained: an item that stocked out five times this month is
/// indistinguishable from one that stocked out once. The ledger cannot supply it either —
/// <c>InventoryTransaction</c> stores the movement, not the balance after it, so counting crossings
/// to zero would mean replaying every transaction for every item from the beginning rather than
/// running one grouped query.
/// </para>
///
/// <para>
/// So this reports what the same data <i>can</i> honestly answer: which medicines are out now, and
/// how long each has been out. Reporting a "frequency" derived from one surviving detection time
/// would be a number that looks like an answer and is not one.
/// </para>
/// </summary>
public sealed record StockOutExposureDto(
    int OpenStockOutCount,
    int LongestOpenDays,
    decimal UnmetDemandQuantity,
    IReadOnlyList<StockOutRowDto> Rows);

public sealed record RecallExposureRowDto(
    Guid ProductRecallId,
    RecallExposureKind ExposureKind,
    int ExposureCount,
    decimal Quantity,
    decimal RetrievedQuantity,
    decimal OutstandingQuantity,
    int PatientCount,
    int AcknowledgedCount);

/// <summary>
/// What a recall actually reached (spec §39, §46.3; HIS-096, HIS-121): how much of each recalled lot
/// left the pharmacy, by the route it left through, and how much has come back.
/// </summary>
public sealed record RecallExposureDto(
    DateOnly FromDate,
    DateOnly ToDate,
    int RecallCount,
    decimal TotalQuantity,
    decimal TotalRetrievedQuantity,
    IReadOnlyList<RecallExposureRowDto> Rows);

// ---- The one reader -------------------------------------------------------------------------------

/// <summary>One dispensed line, flattened with everything any of the cuts needs to group by.</summary>
internal sealed record ConsumptionFact(
    Guid DispenseLineId,
    Guid DispenseId,
    Guid PatientId,
    Guid MedicationConceptId,
    Guid MedicationProductId,
    Guid PharmacyLocationId,
    Guid? DepartmentItemId,
    decimal Quantity);

internal sealed record ReturnFact(Guid DispenseLineId, Guid MedicationConceptId, ReturnDisposition Disposition, decimal Quantity);

/// <summary>
/// Reads the period once and hands every figure the same facts (spec §46.3; HIS-121).
///
/// <para>
/// A single reader rather than one query per figure, because the thing an analytics screen has to
/// get right is that its numbers agree with each other. Five independently-written sums that each
/// decide for themselves what "dispensed in June" means is how a total stops matching its own
/// drill-through.
/// </para>
/// </summary>
internal static class ConsumptionReader
{
    internal static async Task<(List<ConsumptionFact> Lines, List<ReturnFact> Returns)> ReadAsync(
        IApplicationDbContext dbContext,
        DateWindow window,
        Guid? pharmacyLocationId,
        bool controlledOnly,
        CancellationToken cancellationToken)
    {
        // Materialised before the window test: SQLite cannot compare a DateTimeOffset.
        var raw = await dbContext.DispenseLines.AsNoTracking()
            .Select(l => new
            {
                LineId = l.Id,
                l.DispenseId,
                l.MedicationConceptId,
                l.MedicationProductId,
                l.Quantity,
                Dispense = dbContext.Dispenses.Where(d => d.Id == l.DispenseId)
                    .Select(d => new { d.PatientId, d.PharmacyLocationId, d.EncounterId, d.FinalizedAt, d.Status })
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var kept = raw
            .Where(l => l.Dispense is not null
                        && l.Dispense.Status.IsDispensed()
                        && l.Dispense.FinalizedAt is { } finalizedAt
                        && window.Contains(finalizedAt)
                        && (pharmacyLocationId == null || l.Dispense.PharmacyLocationId == pharmacyLocationId))
            .ToList();

        var encounterIds = kept.Select(l => l.Dispense!.EncounterId).Distinct().ToList();

        // The department is the encounter's, by id and never by the legacy free-text field beside it
        // (structured-data policy): a report grouped on typed department names cannot be totalled.
        var departments = await dbContext.Encounters.AsNoTracking()
            .Where(e => encounterIds.Contains(e.Id))
            .Select(e => new { e.Id, e.DepartmentItemId })
            .ToDictionaryAsync(e => e.Id, e => e.DepartmentItemId, cancellationToken);

        if (controlledOnly)
        {
            var controlledIds = await dbContext.MedicationConcepts.AsNoTracking()
                .Where(c => c.IsControlled)
                .Select(c => c.Id)
                .ToListAsync(cancellationToken);

            var controlled = controlledIds.ToHashSet();
            kept = kept.Where(l => controlled.Contains(l.MedicationConceptId)).ToList();
        }

        var lines = kept
            .Select(l => new ConsumptionFact(
                l.LineId,
                l.DispenseId,
                l.Dispense!.PatientId,
                l.MedicationConceptId,
                l.MedicationProductId,
                l.Dispense.PharmacyLocationId,
                departments.GetValueOrDefault(l.Dispense.EncounterId),
                l.Quantity))
            .ToList();

        // Returns are keyed back to the dispense line, which is what makes "how much of what we
        // issued came back" answerable at all (spec §28) — and it is also what lets a return be
        // attributed to the same group as the issue it undoes, whichever way the report is cut.
        var rawReturns = await dbContext.PharmacyReturnLines.AsNoTracking()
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

        var returns = rawReturns
            .Where(r => r.ReturnedAt is { } returnedAt && window.Contains(returnedAt))
            .Select(r => new ReturnFact(r.DispenseLineId, r.MedicationConceptId, r.Disposition, r.Quantity))
            .ToList();

        return (lines, returns);
    }

    /// <summary>Groups the facts by whichever key the dimension picks. The arithmetic lives here once.</summary>
    internal static List<ConsumptionGroupRowDto> Group(
        List<ConsumptionFact> lines,
        List<ReturnFact> returns,
        Func<ConsumptionFact, Guid?> key,
        Func<Guid?, (string Name, string? Code)> label)
    {
        var returnsByLine = returns.GroupBy(r => r.DispenseLineId).ToDictionary(g => g.Key, g => g.ToList());

        return lines
            .GroupBy(key)
            .Select(group =>
            {
                var groupReturns = group
                    .SelectMany(l => returnsByLine.TryGetValue(l.DispenseLineId, out var r) ? r : [])
                    .ToList();

                var dispensed = group.Sum(l => l.Quantity);
                var restocked = groupReturns.Where(r => r.Disposition is ReturnDisposition.Restock).Sum(r => r.Quantity);
                var wasted = groupReturns.Where(r => r.Disposition is ReturnDisposition.Waste).Sum(r => r.Quantity);

                var (name, code) = label(group.Key);

                return new ConsumptionGroupRowDto(
                    group.Key,
                    name,
                    code,
                    dispensed,
                    restocked,
                    wasted,
                    dispensed - restocked,
                    group.Select(l => l.DispenseId).Distinct().Count(),
                    group.Select(l => l.PatientId).Distinct().Count());
            })
            .OrderByDescending(r => r.NetQuantity)
            .ToList();
    }
}

// ---- Grouped consumption ---------------------------------------------------------------------------

public sealed record GetConsumptionByDimensionQuery(
    ConsumptionDimension Dimension = ConsumptionDimension.Medication,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    Guid? PharmacyLocationId = null,
    bool ControlledOnly = false,
    int Limit = 50) : IQuery<Result<ConsumptionByDimensionDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:analytics:read";
}

public sealed class GetConsumptionByDimensionQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetConsumptionByDimensionQuery, Result<ConsumptionByDimensionDto>>
{
    public async Task<Result<ConsumptionByDimensionDto>> Handle(
        GetConsumptionByDimensionQuery request, CancellationToken cancellationToken)
    {
        var to = request.ToDate ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var from = request.FromDate ?? to.AddDays(-30);

        if (to < from)
        {
            return Result.Failure<ConsumptionByDimensionDto>(Error.Validation(
                "Consumption.BadPeriod", "The end of the period cannot precede its start."));
        }

        var window = new DateWindow(from, to);

        var (lines, returns) = await ConsumptionReader.ReadAsync(
            dbContext, window, request.PharmacyLocationId, request.ControlledOnly, cancellationToken);

        if (lines.Count == 0)
            return Result.Success(new ConsumptionByDimensionDto(request.Dimension, from, to, 0m, 0m, 0m, []));

        var labels = await LabelsAsync(dbContext, request.Dimension, lines, cancellationToken);

        var rows = ConsumptionReader.Group(
            lines,
            returns,
            KeyFor(request.Dimension),
            id => labels.TryGetValue(id ?? Guid.Empty, out var label) ? label : ("Unattributed", null));

        return Result.Success(new ConsumptionByDimensionDto(
            request.Dimension,
            from,
            to,
            rows.Sum(r => r.QuantityDispensed),
            rows.Sum(r => r.QuantityReturned),
            rows.Sum(r => r.QuantityWasted),
            rows.Take(Math.Clamp(request.Limit, 1, 500)).ToList()));
    }

    internal static Func<ConsumptionFact, Guid?> KeyFor(ConsumptionDimension dimension) => dimension switch
    {
        ConsumptionDimension.Product => l => l.MedicationProductId,
        ConsumptionDimension.PharmacyLocation => l => l.PharmacyLocationId,
        ConsumptionDimension.Department => l => l.DepartmentItemId,
        _ => l => l.MedicationConceptId,
    };

    /// <summary>
    /// The display name per group id. A department the encounter never recorded groups under one
    /// explicit "Unattributed" row rather than being dropped — a report whose rows do not add up to
    /// its own total is worse than one with an awkward row in it.
    /// </summary>
    internal static async Task<Dictionary<Guid, (string Name, string? Code)>> LabelsAsync(
        IApplicationDbContext dbContext,
        ConsumptionDimension dimension,
        List<ConsumptionFact> lines,
        CancellationToken cancellationToken)
    {
        switch (dimension)
        {
            case ConsumptionDimension.Product:
            {
                var ids = lines.Select(l => l.MedicationProductId).Distinct().ToList();

                return await dbContext.MedicationProducts.AsNoTracking()
                    .Where(p => ids.Contains(p.Id))
                    .Select(p => new { p.Id, p.BrandNameEn, p.Code })
                    .ToDictionaryAsync(p => p.Id, p => (p.BrandNameEn, (string?)p.Code), cancellationToken);
            }

            case ConsumptionDimension.PharmacyLocation:
            {
                var ids = lines.Select(l => l.PharmacyLocationId).Distinct().ToList();

                return await dbContext.PharmacyLocations.AsNoTracking()
                    .Where(p => ids.Contains(p.Id))
                    .Select(p => new { p.Id, p.NameEn, p.Code })
                    .ToDictionaryAsync(p => p.Id, p => (p.NameEn, (string?)p.Code), cancellationToken);
            }

            case ConsumptionDimension.Department:
            {
                var ids = lines.Select(l => l.DepartmentItemId).OfType<Guid>().Distinct().ToList();

                return await dbContext.ClinicalCatalogItems.AsNoTracking()
                    .Where(i => ids.Contains(i.Id))
                    .Select(i => new { i.Id, i.NameEn, i.Code })
                    .ToDictionaryAsync(i => i.Id, i => (i.NameEn, (string?)i.Code), cancellationToken);
            }

            default:
            {
                var ids = lines.Select(l => l.MedicationConceptId).Distinct().ToList();

                var concepts = await dbContext.MedicationConcepts.AsNoTracking()
                    .Where(c => ids.Contains(c.Id))
                    .Select(c => new { c.Id, c.GenericNameEn, c.StrengthDisplay, c.Code })
                    .ToListAsync(cancellationToken);

                return concepts.ToDictionary(
                    c => c.Id,
                    c => (c.StrengthDisplay is null ? c.GenericNameEn : $"{c.GenericNameEn} {c.StrengthDisplay}", (string?)c.Code));
            }
        }
    }
}

// ---- Fast and slow movers ----------------------------------------------------------------------------

public sealed record GetMedicationMoversQuery(
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    Guid? PharmacyLocationId = null,
    int Count = 10) : IQuery<Result<MoversDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:analytics:read";
}

public sealed class GetMedicationMoversQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetMedicationMoversQuery, Result<MoversDto>>
{
    public async Task<Result<MoversDto>> Handle(GetMedicationMoversQuery request, CancellationToken cancellationToken)
    {
        var to = request.ToDate ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var from = request.FromDate ?? to.AddDays(-30);

        if (to < from)
        {
            return Result.Failure<MoversDto>(Error.Validation(
                "Consumption.BadPeriod", "The end of the period cannot precede its start."));
        }

        var (lines, returns) = await ConsumptionReader.ReadAsync(
            dbContext, new DateWindow(from, to), request.PharmacyLocationId, controlledOnly: false, cancellationToken);

        if (lines.Count == 0)
            return Result.Success(new MoversDto(from, to, 0m, 0, [], []));

        var labels = await GetConsumptionByDimensionQueryHandler.LabelsAsync(
            dbContext, ConsumptionDimension.Medication, lines, cancellationToken);

        var grouped = ConsumptionReader.Group(
            lines,
            returns,
            l => l.MedicationConceptId,
            id => labels.TryGetValue(id ?? Guid.Empty, out var label) ? label : ("Unattributed", null));

        var total = grouped.Sum(r => r.NetQuantity);
        var count = Math.Clamp(request.Count, 1, 100);

        // Ranked once, then read from both ends. Two separate orderings could disagree about ties.
        var ranked = grouped
            .Select((row, index) => new MoverRowDto(
                index + 1,
                row.GroupId ?? Guid.Empty,
                row.GroupName,
                row.GroupCode ?? string.Empty,
                row.NetQuantity,
                row.DispenseCount,
                total == 0m ? 0m : Math.Round(row.NetQuantity / total * 100m, 2)))
            .ToList();

        var fastest = ranked.Take(count).ToList();

        // The slow end keeps the ranks it has in the full ordering, so a reader can see it is
        // position 48 of 50 rather than "1st slowest", which reads like the opposite of what it is.
        var slowest = ranked.AsEnumerable().Reverse().Take(count).ToList();

        return Result.Success(new MoversDto(from, to, total, ranked.Count, fastest, slowest));
    }
}

// ---- The drill-through ---------------------------------------------------------------------------------

public sealed record GetConsumptionDrillQuery(
    ConsumptionDimension Dimension,
    Guid? GroupId,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    Guid? PharmacyLocationId = null,
    int Limit = 200) : IQuery<Result<ConsumptionDrillDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:analytics:read";
}

public sealed class GetConsumptionDrillQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetConsumptionDrillQuery, Result<ConsumptionDrillDto>>
{
    public async Task<Result<ConsumptionDrillDto>> Handle(
        GetConsumptionDrillQuery request, CancellationToken cancellationToken)
    {
        var to = request.ToDate ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var from = request.FromDate ?? to.AddDays(-30);

        if (to < from)
        {
            return Result.Failure<ConsumptionDrillDto>(Error.Validation(
                "Consumption.BadPeriod", "The end of the period cannot precede its start."));
        }

        // The same reader and the same key function the figure used, so the rows behind a cell are
        // by construction the rows that made it. A separately-written drill query is how a total
        // stops matching its own detail.
        var (lines, _) = await ConsumptionReader.ReadAsync(
            dbContext, new DateWindow(from, to), request.PharmacyLocationId, controlledOnly: false, cancellationToken);

        var key = GetConsumptionByDimensionQueryHandler.KeyFor(request.Dimension);
        var behind = lines.Where(l => key(l) == request.GroupId).ToList();

        if (behind.Count == 0)
            return Result.Success(new ConsumptionDrillDto(request.Dimension, request.GroupId, from, to, 0m, 0, []));

        var lineIds = behind.Select(l => l.DispenseLineId).ToList();

        var detail = await dbContext.DispenseLines.AsNoTracking()
            .Where(l => lineIds.Contains(l.Id))
            .Select(l => new
            {
                l.Id,
                l.DispenseId,
                l.MedicationConceptId,
                l.MedicationProductId,
                l.LotNumber,
                l.Quantity,
            })
            .ToListAsync(cancellationToken);

        var dispenseIds = detail.Select(d => d.DispenseId).Distinct().ToList();

        var dispenses = await dbContext.Dispenses.AsNoTracking()
            .Where(d => dispenseIds.Contains(d.Id))
            .Select(d => new { d.Id, d.Number, d.FinalizedAt, d.PatientId, d.PharmacyLocationId, d.EncounterId })
            .ToDictionaryAsync(d => d.Id, cancellationToken);

        var patients = await dbContext.Patients.AsNoTracking()
            .Where(p => dispenses.Values.Select(d => d.PatientId).Contains(p.Id))
            .Select(p => new { p.Id, p.Name.FirstName, p.Name.LastName, p.Mrn })
            .ToDictionaryAsync(p => p.Id, p => ($"{p.FirstName} {p.LastName}".Trim(), p.Mrn), cancellationToken);

        var conceptLabels = await GetConsumptionByDimensionQueryHandler.LabelsAsync(
            dbContext, ConsumptionDimension.Medication, behind, cancellationToken);
        var productLabels = await GetConsumptionByDimensionQueryHandler.LabelsAsync(
            dbContext, ConsumptionDimension.Product, behind, cancellationToken);
        var locationLabels = await GetConsumptionByDimensionQueryHandler.LabelsAsync(
            dbContext, ConsumptionDimension.PharmacyLocation, behind, cancellationToken);
        var departmentLabels = await GetConsumptionByDimensionQueryHandler.LabelsAsync(
            dbContext, ConsumptionDimension.Department, behind, cancellationToken);

        var departmentByLine = behind.ToDictionary(l => l.DispenseLineId, l => l.DepartmentItemId);

        var rows = detail
            .Select(d =>
            {
                var dispense = dispenses[d.DispenseId];
                var patient = patients.GetValueOrDefault(dispense.PatientId);
                var departmentId = departmentByLine.GetValueOrDefault(d.Id);

                return new ConsumptionDrillRowDto(
                    d.DispenseId,
                    dispense.Number,
                    dispense.FinalizedAt,
                    dispense.PatientId,
                    patient.Item1 ?? string.Empty,
                    patient.Item2,
                    d.MedicationConceptId,
                    conceptLabels.TryGetValue(d.MedicationConceptId, out var concept) ? concept.Name : string.Empty,
                    d.MedicationProductId,
                    productLabels.TryGetValue(d.MedicationProductId, out var product) ? product.Name : string.Empty,
                    dispense.PharmacyLocationId,
                    locationLabels.TryGetValue(dispense.PharmacyLocationId, out var location) ? location.Name : string.Empty,
                    departmentId is { } department && departmentLabels.TryGetValue(department, out var label) ? label.Name : null,
                    d.LotNumber,
                    d.Quantity);
            })
            // Materialised before ordering: SQLite cannot order by a DateTimeOffset.
            .OrderByDescending(r => r.FinalizedAt ?? DateTimeOffset.MinValue)
            .ToList();

        return Result.Success(new ConsumptionDrillDto(
            request.Dimension,
            request.GroupId,
            from,
            to,
            rows.Sum(r => r.Quantity),
            rows.Count,
            rows.Take(Math.Clamp(request.Limit, 1, 1000)).ToList()));
    }
}

// ---- Stock-outs ---------------------------------------------------------------------------------------

public sealed record GetStockOutExposureQuery(Guid? PharmacyLocationId = null, int Limit = 100)
    : IQuery<Result<StockOutExposureDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:analytics:read";
}

public sealed class GetStockOutExposureQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetStockOutExposureQuery, Result<StockOutExposureDto>>
{
    public async Task<Result<StockOutExposureDto>> Handle(
        GetStockOutExposureQuery request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;

        var open = await dbContext.PharmacyStockWorklistItems.AsNoTracking()
            .Where(w => w.Kind == PharmacyStockWorklistKind.StockOut && w.ResolvedAt == null)
            .Where(w => request.PharmacyLocationId == null || w.PharmacyLocationId == request.PharmacyLocationId)
            .Select(w => new
            {
                w.PharmacyLocationId,
                w.MedicationConceptId,
                w.MedicationProductId,
                w.DetectedAt,
                w.OpenDemandCount,
                w.OpenDemandQuantity,
            })
            .ToListAsync(cancellationToken);

        if (open.Count == 0)
            return Result.Success(new StockOutExposureDto(0, 0, 0m, []));

        var locationIds = open.Select(w => w.PharmacyLocationId).Distinct().ToList();

        var locations = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(p => locationIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.NameEn, cancellationToken);

        var conceptIds = open.Select(w => w.MedicationConceptId).Distinct().ToList();

        var concepts = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => conceptIds.Contains(c.Id))
            .Select(c => new { c.Id, c.GenericNameEn, c.StrengthDisplay })
            .ToDictionaryAsync(
                c => c.Id,
                c => c.StrengthDisplay is null ? c.GenericNameEn : $"{c.GenericNameEn} {c.StrengthDisplay}",
                cancellationToken);

        // Materialised before the arithmetic: SQLite cannot subtract two DateTimeOffsets in SQL.
        var rows = open
            .Select(w => new StockOutRowDto(
                w.PharmacyLocationId,
                locations.GetValueOrDefault(w.PharmacyLocationId) ?? string.Empty,
                w.MedicationConceptId,
                concepts.GetValueOrDefault(w.MedicationConceptId) ?? string.Empty,
                w.MedicationProductId,
                w.DetectedAt,
                (int)(now - w.DetectedAt).TotalDays,
                w.OpenDemandCount,
                w.OpenDemandQuantity))
            .OrderByDescending(r => r.OpenDays)
            .ThenByDescending(r => r.OpenDemandQuantity)
            .ToList();

        return Result.Success(new StockOutExposureDto(
            rows.Count,
            rows.Max(r => r.OpenDays),
            rows.Sum(r => r.OpenDemandQuantity),
            rows.Take(Math.Clamp(request.Limit, 1, 500)).ToList()));
    }
}

// ---- Recall exposure ------------------------------------------------------------------------------------

public sealed record GetRecallExposureQuery(DateOnly? FromDate = null, DateOnly? ToDate = null)
    : IQuery<Result<RecallExposureDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:analytics:read";
}

public sealed class GetRecallExposureQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetRecallExposureQuery, Result<RecallExposureDto>>
{
    public async Task<Result<RecallExposureDto>> Handle(
        GetRecallExposureQuery request, CancellationToken cancellationToken)
    {
        var to = request.ToDate ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var from = request.FromDate ?? to.AddDays(-90);

        if (to < from)
        {
            return Result.Failure<RecallExposureDto>(Error.Validation(
                "Consumption.BadPeriod", "The end of the period cannot precede its start."));
        }

        var window = new DateWindow(from, to);

        // Windowed on the RECALL'S announcement date, not on when the follow-up row happened to be
        // written. CreatedAt is an audit stamp the infrastructure sets; "which recalls ran in June"
        // is a question about the recall, and a backfilled or regenerated follow-up must not move a
        // recall into a different month.
        var raw = await dbContext.RecallFollowUps.AsNoTracking()
            .Select(f => new
            {
                f.ProductRecallId,
                f.ExposureKind,
                f.Quantity,
                f.RetrievedQuantity,
                f.PatientId,
                f.AcknowledgedAt,
                AnnouncedAt = dbContext.ProductRecalls.Where(r => r.Id == f.ProductRecallId)
                    .Select(r => (DateTimeOffset?)r.AnnouncedAt).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        // Materialised before the window test: SQLite cannot compare a DateTimeOffset.
        var kept = raw.Where(f => f.AnnouncedAt is { } announcedAt && window.Contains(announcedAt)).ToList();

        if (kept.Count == 0)
            return Result.Success(new RecallExposureDto(from, to, 0, 0m, 0m, []));

        // Grouped by recall and by the route the lot left through, because "where did it go" has
        // four different answers with four different chases behind them (spec §39).
        var rows = kept
            .GroupBy(f => new { f.ProductRecallId, f.ExposureKind })
            .Select(g => new RecallExposureRowDto(
                g.Key.ProductRecallId,
                g.Key.ExposureKind,
                g.Count(),
                g.Sum(f => f.Quantity),
                g.Sum(f => f.RetrievedQuantity),
                g.Sum(f => f.Quantity) - g.Sum(f => f.RetrievedQuantity),
                g.Select(f => f.PatientId).OfType<Guid>().Distinct().Count(),
                g.Count(f => f.AcknowledgedAt != null)))
            .OrderByDescending(r => r.OutstandingQuantity)
            .ThenByDescending(r => r.Quantity)
            .ToList();

        return Result.Success(new RecallExposureDto(
            from,
            to,
            kept.Select(f => f.ProductRecallId).Distinct().Count(),
            rows.Sum(r => r.Quantity),
            rows.Sum(r => r.RetrievedQuantity),
            rows));
    }
}
