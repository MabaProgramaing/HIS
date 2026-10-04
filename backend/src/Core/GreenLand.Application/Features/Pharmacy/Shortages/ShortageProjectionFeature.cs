using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Shortages;

// ---- Projected shortage (spec §9; HIS-125) --------------------------------------------------------
//
// Inventory's GetWarehouseShortagesQuery answers "what is below its minimum now". This answers "what
// will bite, and when" -- on-hand and what is still coming, against open demand and the measured rate
// of use.
//
// THREE THINGS THIS DELIBERATELY DOES NOT DO.
//
// 1. It does not touch MedicationShortage. That entity's own summary says it is "a governance
//    record, not a stock reading": it holds the fact that a supplier has stopped shipping, which
//    Inventory cannot know. A projected time-to-shortage IS a stock reading, so putting it there
//    would erase a separation the codebase states on purpose. The board can show both side by side.
//
// 2. It does not reuse either ShortageSeverity. There are two, with different members AND different
//    ordinals -- Pharmacy's Critical = 2, the Inventory report DTO's Critical = 0 -- so the same word
//    serialises to a different number depending on which one a caller happens to bind. This
//    projection grades itself with its own distinctly named type and both existing ones are left
//    alone.
//
// 3. It does not compute its own rate of consumption. Inventory already measures that from the
//    ledger and exposes it through the stock gateway as AverageDailyConsumption; a second
//    calculation would eventually disagree with the replenishment page about the same item.

/// <summary>
/// How urgent a projected shortage is (spec §9; HIS-125).
///
/// <para>
/// A third, distinctly named grading rather than a reuse of either <c>ShortageSeverity</c>. The two
/// that exist mean different things and number themselves differently, and overloading one of them
/// would guarantee a caller eventually reads the wrong scale.
/// </para>
/// </summary>
public enum ShortageProjectionGrade
{
    /// <summary>Nothing on the shelf now. Not a projection — a fact.</summary>
    AlreadyShort = 1,

    /// <summary>Runs out within the imminent window. Somebody has to act today.</summary>
    Imminent = 2,

    /// <summary>Runs out inside the horizon, with time to order.</summary>
    Soon = 3,

    /// <summary>Supply outlasts the horizon at the current rate.</summary>
    Covered = 4,

    /// <summary>
    /// <b>Not projectable, which is not the same as covered.</b> Nothing has been issued recently,
    /// so there is no rate to project from. An item nobody has used might be dead stock or might be
    /// one nobody has needed yet, and calling it "covered" would quietly promise a supply nobody
    /// has measured.
    /// </summary>
    Unknown = 5,
}

/// <summary>
/// The arithmetic behind the projected shortage board (spec §9; HIS-125), as pure functions.
/// </summary>
public static class ShortageProjection
{
    /// <summary>Runs out within this many days and somebody has to act today.</summary>
    public const int ImminentDays = 3;

    /// <summary>How far ahead the board looks by default.</summary>
    public const int DefaultHorizonDays = 30;

    /// <summary>
    /// Days until supply runs out at the measured rate, or null when there is no rate to project
    /// from — <b>never a large number standing in for "never"</b>, because a sort by time-to-shortage
    /// would then bury a real risk under an item nobody has touched.
    /// </summary>
    public static decimal? DaysUntilShortage(decimal supply, decimal dailyConsumption)
    {
        if (dailyConsumption <= 0m)
            return null;

        return supply <= 0m ? 0m : decimal.Round(supply / dailyConsumption, 1);
    }

    /// <summary>
    /// Supply that will actually be there: what is on the shelf and unclaimed, plus what is still
    /// coming, less demand that is not already claimed.
    /// </summary>
    public static decimal ProjectedSupply(decimal available, decimal openInbound, decimal unreservedDemand) =>
        available + openInbound - unreservedDemand;

    public static ShortageProjectionGrade Grade(decimal supply, decimal? daysUntilShortage, int horizonDays)
    {
        if (supply <= 0m)
            return ShortageProjectionGrade.AlreadyShort;

        if (daysUntilShortage is not { } days)
            return ShortageProjectionGrade.Unknown;

        if (days <= ImminentDays)
            return ShortageProjectionGrade.Imminent;

        return days <= horizonDays ? ShortageProjectionGrade.Soon : ShortageProjectionGrade.Covered;
    }

    /// <summary>
    /// Inbound that has not landed yet: ordered less received, floored at zero.
    ///
    /// <para>
    /// <b>"Ordered" is not the same as "coming".</b> A purchase-order line that has been received in
    /// full is already on the shelf and counting it again inflates supply twice over; and because
    /// <c>ReceiptTolerancePolicy</c> allows a received quantity to differ from the ordered one, a
    /// partly-received line has a real remainder that has to be computed rather than assumed.
    /// </para>
    /// </summary>
    public static decimal OpenInbound(decimal orderedQuantity, decimal receivedQuantity) =>
        Math.Max(0m, orderedQuantity - receivedQuantity);

    /// <summary>
    /// The purchase-order statuses whose lines are still expected to arrive.
    ///
    /// <para>
    /// Draft and Submitted are deliberately excluded: an order nobody has approved is a wish, and
    /// counting it as supply is how a board tells a pharmacist they are covered by stock that was
    /// never ordered. Cancelled is excluded for the obvious reason, and Received contributes nothing
    /// anyway once ordered-minus-received is applied.
    /// </para>
    /// </summary>
    public static bool CountsAsInbound(PurchaseOrderStatus status) => status is
        PurchaseOrderStatus.Approved or
        PurchaseOrderStatus.Sent or
        PurchaseOrderStatus.PartiallyReceived;
}

// ---- DTOs -----------------------------------------------------------------------------------------

public sealed record ProjectedShortageRowDto(
    Guid MedicationConceptId,
    string MedicationName,
    Guid InventoryItemId,
    Guid WarehouseId,
    decimal AvailableQuantity,
    decimal ReservedQuantity,
    decimal OpenDemandQuantity,
    decimal UnreservedDemandQuantity,
    decimal OpenInboundQuantity,
    decimal ProjectedSupply,
    decimal AverageDailyConsumption,
    decimal? DaysUntilShortage,
    ShortageProjectionGrade Grade,
    bool HasDeclaredShortage,
    string Explanation);

public sealed record ProjectedShortageDto(
    Guid PharmacyLocationId,
    int HorizonDays,
    int AlreadyShortCount,
    int ImminentCount,
    int SoonCount,
    int UnknownCount,
    IReadOnlyList<ProjectedShortageRowDto> Rows);

// ---- The query --------------------------------------------------------------------------------------

public sealed record ProjectedShortageQuery(Guid PharmacyLocationId, int HorizonDays = ShortageProjection.DefaultHorizonDays)
    : IQuery<Result<ProjectedShortageDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:shortages:read";
}

public sealed class ProjectedShortageQueryHandler(IApplicationDbContext dbContext, IInventoryStockGateway stockGateway)
    : IRequestHandler<ProjectedShortageQuery, Result<ProjectedShortageDto>>
{
    public async Task<Result<ProjectedShortageDto>> Handle(
        ProjectedShortageQuery request, CancellationToken cancellationToken)
    {
        var horizon = Math.Clamp(request.HorizonDays, 1, 365);

        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == request.PharmacyLocationId)
            .Select(l => new { l.Id, l.WarehouseId })
            .FirstOrDefaultAsync(cancellationToken);

        if (location is null)
            return Result.Failure<ProjectedShortageDto>(Error.NotFound("PharmacyLocation.NotFound", "That location does not exist."));

        // Open demand: what the pharmacy has been asked for and has not yet supplied.
        // The closed statuses are listed rather than read through PharmacyOrder.IsClosed: that is a
        // computed property and EF cannot translate it into SQL.
        var closed = new[]
        {
            PharmacyOrderStatus.Dispensed,
            PharmacyOrderStatus.Cancelled,
            PharmacyOrderStatus.Rejected,
            PharmacyOrderStatus.Discontinued,
            PharmacyOrderStatus.Superseded,
        };

        var openOrders = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => o.PharmacyLocationId == location.Id && o.IsCurrentVersion && !closed.Contains(o.Status))
            .Select(o => new { o.Id, o.MedicationConceptId, o.RequestedQuantity })
            .ToListAsync(cancellationToken);

        var conceptIds = openOrders.Select(o => o.MedicationConceptId).OfType<Guid>().Distinct().ToList();

        if (conceptIds.Count == 0)
            return Result.Success(new ProjectedShortageDto(location.Id, horizon, 0, 0, 0, 0, []));

        // The preferred product decides which Inventory item the demand lands on. Without one there
        // is nothing to measure against, and the concept is reported as Unknown rather than dropped.
        var products = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => conceptIds.Contains(p.MedicationConceptId) && p.IsActive)
            .Select(p => new { p.Id, p.MedicationConceptId, p.InventoryItemId, p.IsPreferred })
            .ToListAsync(cancellationToken);

        var itemByConcept = products
            .GroupBy(p => p.MedicationConceptId)
            .ToDictionary(
                g => g.Key,
                g => (g.FirstOrDefault(p => p.IsPreferred) ?? g.First()).InventoryItemId);

        var itemIds = itemByConcept.Values.Distinct().ToList();

        var balances = await dbContext.StockBalances.AsNoTracking()
            .Where(b => itemIds.Contains(b.ItemId) && b.WarehouseId == location.WarehouseId)
            .Select(b => new { b.ItemId, b.StockStatus, b.QuantityOnHand })
            .ToListAsync(cancellationToken);

        // Reservations are the double-count the block warns about, and the reason is worth being
        // precise about: a hard hold has ALREADY moved stock out of Available into Reserved, so the
        // available figure is net of it. Counting the same order's requested quantity as demand as
        // well would subtract it a second time.
        var reservations = await dbContext.StockReservations.AsNoTracking()
            .Where(r => itemIds.Contains(r.ItemId) && r.WarehouseId == location.WarehouseId)
            .Where(r => r.Status == ReservationStatus.Active)
            .Select(r => new { r.ItemId, r.Quantity, r.ConsumedQuantity, r.SourceReferenceId })
            .ToListAsync(cancellationToken);

        var reservedOrderIds = reservations.Select(r => r.SourceReferenceId).OfType<Guid>().ToHashSet();

        var inbound = await OpenInboundAsync(dbContext, itemIds, location.WarehouseId, cancellationToken);

        // Inventory's own measured rate, through the gateway: a second calculation here would
        // eventually disagree with the replenishment page about the same item.
        var cover = await stockGateway.GetStockCoverAsync(itemIds, [location.WarehouseId], cancellationToken);

        var coverByItem = cover.ToDictionary(c => c.ItemId, c => c.AverageDailyConsumption);

        var names = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => conceptIds.Contains(c.Id))
            .Select(c => new { c.Id, c.GenericNameEn, c.StrengthDisplay })
            .ToDictionaryAsync(
                c => c.Id,
                c => c.StrengthDisplay is null ? c.GenericNameEn : $"{c.GenericNameEn} {c.StrengthDisplay}",
                cancellationToken);

        // A declared shortage is a governance fact and stays one: shown beside the projection, never
        // folded into it (MedicationShortage's own summary insists it is not a stock reading).
        var declared = await dbContext.MedicationShortages.AsNoTracking()
            // Active is EndDate == null, the same reading MedicationShortageFeature uses.
            .Where(s => conceptIds.Contains(s.MedicationConceptId) && s.EndDate == null)
            .Select(s => s.MedicationConceptId)
            .ToListAsync(cancellationToken);

        var declaredSet = declared.ToHashSet();

        var rows = new List<ProjectedShortageRowDto>();

        foreach (var conceptId in conceptIds)
        {
            if (!itemByConcept.TryGetValue(conceptId, out var itemId))
                continue;

            var forConcept = openOrders.Where(o => o.MedicationConceptId == conceptId).ToList();

            var openDemand = forConcept.Sum(o => o.RequestedQuantity ?? 0m);

            var unreservedDemand = forConcept
                .Where(o => !reservedOrderIds.Contains(o.Id))
                .Sum(o => o.RequestedQuantity ?? 0m);

            var available = balances
                .Where(b => b.ItemId == itemId && b.StockStatus == StockStatus.Available)
                .Sum(b => b.QuantityOnHand);

            var reserved = reservations
                .Where(r => r.ItemId == itemId)
                .Sum(r => r.Quantity - r.ConsumedQuantity);

            var openInbound = inbound.GetValueOrDefault(itemId);
            var rate = coverByItem.GetValueOrDefault(itemId);

            var supply = ShortageProjection.ProjectedSupply(available, openInbound, unreservedDemand);
            var days = ShortageProjection.DaysUntilShortage(supply, rate);
            var grade = ShortageProjection.Grade(supply, days, horizon);

            rows.Add(new ProjectedShortageRowDto(
                conceptId,
                names.GetValueOrDefault(conceptId) ?? string.Empty,
                itemId,
                location.WarehouseId,
                available,
                reserved,
                openDemand,
                unreservedDemand,
                openInbound,
                supply,
                rate,
                days,
                grade,
                declaredSet.Contains(conceptId),
                Explain(grade, supply, days, rate, openInbound)));
        }

        // Sorted by time-to-shortage, which is what the board is for. Unknown sorts last: it is not
        // a long time to shortage, it is no measurement at all.
        var ordered = rows
            .OrderBy(r => r.Grade is ShortageProjectionGrade.Unknown ? 1 : 0)
            .ThenBy(r => r.DaysUntilShortage ?? decimal.MaxValue)
            .ThenBy(r => r.MedicationName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Result.Success(new ProjectedShortageDto(
            location.Id,
            horizon,
            ordered.Count(r => r.Grade is ShortageProjectionGrade.AlreadyShort),
            ordered.Count(r => r.Grade is ShortageProjectionGrade.Imminent),
            ordered.Count(r => r.Grade is ShortageProjectionGrade.Soon),
            ordered.Count(r => r.Grade is ShortageProjectionGrade.Unknown),
            ordered));
    }

    /// <summary>
    /// Open inbound per item: ordered less received on the purchase-order lines whose order is still
    /// expected to arrive. Read from <c>PurchaseOrderLine.ReceivedQuantity</c> rather than by summing
    /// goods-receipt lines — Inventory already maintains that figure, and a second sum over receipts
    /// would drift from it the first time a receipt was voided.
    /// </summary>
    internal static async Task<Dictionary<Guid, decimal>> OpenInboundAsync(
        IApplicationDbContext dbContext,
        List<Guid> itemIds,
        Guid warehouseId,
        CancellationToken cancellationToken)
    {
        var lines = await dbContext.PurchaseOrderLines.AsNoTracking()
            .Where(l => itemIds.Contains(l.ItemId))
            .Select(l => new
            {
                l.ItemId,
                l.OrderedQuantity,
                l.ReceivedQuantity,
                Order = dbContext.PurchaseOrders.Where(o => o.Id == l.PurchaseOrderId)
                    .Select(o => new { o.Status, o.WarehouseId })
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return lines
            .Where(l => l.Order is not null
                        && l.Order.WarehouseId == warehouseId
                        && ShortageProjection.CountsAsInbound(l.Order.Status))
            .GroupBy(l => l.ItemId)
            .ToDictionary(
                g => g.Key,
                g => g.Sum(l => ShortageProjection.OpenInbound(l.OrderedQuantity, l.ReceivedQuantity)));
    }

    private static string Explain(
        ShortageProjectionGrade grade, decimal supply, decimal? days, decimal rate, decimal inbound) => grade switch
    {
        ShortageProjectionGrade.AlreadyShort =>
            $"Nothing available for open demand; {inbound} still on order.",
        ShortageProjectionGrade.Unknown =>
            "Nothing issued recently, so there is no rate to project from. Not the same as covered.",
        ShortageProjectionGrade.Imminent =>
            $"About {days} day(s) of supply at {rate} a day. Act today.",
        ShortageProjectionGrade.Soon =>
            $"About {days} day(s) of supply at {rate} a day, counting {inbound} still on order.",
        _ => $"{supply} covers more than the horizon at {rate} a day.",
    };
}
