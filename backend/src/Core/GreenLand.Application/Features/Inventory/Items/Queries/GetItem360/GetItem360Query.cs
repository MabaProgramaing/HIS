using System.Security.Cryptography;
using System.Text;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Items.DTOs;
using GreenLand.Application.Features.Inventory.Replenishment.Queries.GetStockCover;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Items.Queries.GetItem360;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record Item360BalanceDto(
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    Guid? LocationId,
    string? LocationCode,
    StockStatus StockStatus,
    decimal QuantityOnHand);

public sealed record Item360LotDto(
    Guid LotId,
    string LotNumber,
    DateOnly? ExpiryDate,
    int? DaysUntilExpiry,
    bool IsRecallBlocked,
    decimal QuantityOnHand,
    int WarehouseCount);

public sealed record Item360MovementDto(
    Guid Id,
    InventoryTransactionType Type,
    bool IsInbound,
    Guid WarehouseId,
    string WarehouseCode,
    decimal Quantity,
    string? LotNumber,
    string? ReferenceNumber,
    string? ReasonCode,
    decimal? UnitCost,
    DateTimeOffset OccurredAt);

public sealed record Item360SupplierDto(
    Guid SupplierId,
    string SupplierCode,
    string SupplierName,
    bool IsPreferred,
    bool IsApproved,
    int? LeadTimeDays,
    decimal? LastPrice,
    string? Currency,
    DateOnly? LastPriceEffectiveDate,
    decimal? LastReceiptUnitCost,
    DateTimeOffset? LastReceiptAt);

public sealed record Item360CoverDto(
    Guid WarehouseId,
    string WarehouseCode,
    decimal OnHand,
    decimal AverageDailyConsumption,
    decimal? CoverDays,
    int? SupplierLeadTimeDays,
    StockCoverStatus Status,
    decimal? ReorderPoint,
    decimal? ParQuantity,
    decimal? SafetyStock);

public sealed record Item360DocumentDto(
    string Kind,
    Guid Id,
    string Number,
    string Status,
    Guid WarehouseId,
    string WarehouseCode,
    decimal Quantity,
    decimal Outstanding,
    DateOnly? ExpectedDate,
    string Route);

public sealed record Item360RecallDto(
    Guid Id,
    string Number,
    RecallClassification Classification,
    ProductRecallStatus Status,
    string Reason,
    DateTimeOffset AnnouncedAt,
    int BlockedLotCount);

public sealed record Item360SummaryDto(
    decimal TotalOnHand,
    decimal AvailableOnHand,
    decimal QuarantinedOnHand,
    int WarehouseCount,
    int LotCount,
    int ExpiringSoonLotCount,
    int OpenRecallCount,
    int OpenDocumentCount,
    DateTimeOffset? LastMovementAt);

/// <summary>Everything about one item, on one page (HIS-064).</summary>
public sealed record Item360Dto(
    ItemDto Item,
    Item360SummaryDto Summary,
    IReadOnlyList<Item360BalanceDto> Balances,
    IReadOnlyList<Item360LotDto> Lots,
    IReadOnlyList<Item360MovementDto> Movements,
    IReadOnlyList<Item360SupplierDto> Suppliers,
    IReadOnlyList<Item360CoverDto> Cover,
    IReadOnlyList<Item360DocumentDto> OpenDocuments,
    IReadOnlyList<Item360RecallDto> Recalls,
    /// <summary>A weak validator over the parts that change: the controller answers 304 when the client already holds it.</summary>
    string ETag,
    DateTimeOffset GeneratedAt);

// ---- Query -----------------------------------------------------------------------------------

/// <summary>
/// Item 360 (HIS-064): the item's facts, which live in the ledger, the lots, the orders, the
/// supplier catalogue and the reports, read once as grouped sub-queries -- balances summed in SQL by
/// warehouse, location and status; lots with their stock folded in; the last movements; the
/// suppliers with their catalogue price and last receipt cost; days of cover and par levels per
/// warehouse; open purchase-order lines and announced shipments; recalls. Facility-scoped through
/// the warehouse, so a restricted caller sees their own stock and documents only.
/// </summary>
public sealed record GetItem360Query(
    Guid ItemId,
    int MovementLimit = 50,
    int ExpiringWithinDays = 90) : IQuery<Result<Item360Dto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:items:read";

    public Guid? FacilityId { get; set; }
}

public sealed class GetItem360QueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetItem360Query, Result<Item360Dto>>
{
    public async Task<Result<Item360Dto>> Handle(GetItem360Query request, CancellationToken cancellationToken)
    {
        var item = await dbContext.Items.AsNoTracking()
            .Where(i => i.Id == request.ItemId)
            .ProjectToDto(dbContext)
            .FirstOrDefaultAsync(cancellationToken);

        if (item is null)
            return Result.Failure<Item360Dto>(Error.NotFound("Item.NotFound", $"Item '{request.ItemId}' was not found."));

        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var expiryCutoff = today.AddDays(request.ExpiringWithinDays);

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .InFacility(dbContext, request.FacilityId, w => w.Id)
            .Select(w => new { w.Id, w.Code, w.Name })
            .ToDictionaryAsync(w => w.Id, cancellationToken);
        var warehouseIds = warehouses.Keys.ToList();

        // Balances: one GROUP BY, not the balance rows.
        var balances = await Item360Reader.BalancesQuery(dbContext, request.ItemId, warehouseIds)
            .ToListAsync(cancellationToken);

        var locationIds = balances.Where(b => b.LocationId != null).Select(b => b.LocationId!.Value).Distinct().ToList();
        var locations = locationIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.WarehouseLocations.AsNoTracking()
                .Where(l => locationIds.Contains(l.Id))
                .ToDictionaryAsync(l => l.Id, l => l.Code, cancellationToken);

        var balanceDtos = balances
            .Select(b => new Item360BalanceDto(
                b.WarehouseId,
                warehouses[b.WarehouseId].Code,
                warehouses[b.WarehouseId].Name,
                b.LocationId,
                b.LocationId is { } lid ? locations.GetValueOrDefault(lid) : null,
                b.StockStatus,
                b.QuantityOnHand))
            .OrderBy(b => b.WarehouseCode).ThenBy(b => b.LocationCode).ThenBy(b => b.StockStatus)
            .ToList();

        // Lots with their stock folded in (a lot no warehouse in scope holds still shows, at zero).
        var lots = await Item360Reader.LotsQuery(dbContext, request.ItemId, warehouseIds).ToListAsync(cancellationToken);
        var lotDtos = lots
            .Select(l => new Item360LotDto(
                l.Id,
                l.LotNumber,
                l.ExpiryDate,
                l.ExpiryDate is { } expiry ? expiry.DayNumber - today.DayNumber : null,
                l.IsRecallBlocked,
                l.QuantityOnHand,
                l.WarehouseCount))
            .OrderBy(l => l.ExpiryDate ?? DateOnly.MaxValue).ThenBy(l => l.LotNumber)
            .ToList();

        // Movements: the latest N. Ordered by time then id: two postings in the same millisecond share a
        // v7 prefix, and the id alone would put them in random order.
        var movements = await dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.ItemId == request.ItemId && warehouseIds.Contains(t.WarehouseId))
            .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id)
            .Take(request.MovementLimit)
            .Select(t => new { t.Id, t.Type, t.WarehouseId, t.Quantity, t.LotNumber, t.ReferenceNumber, t.ReasonCode, t.UnitCost, t.CreatedAt })
            .ToListAsync(cancellationToken);
        var movementDtos = movements
            .Select(t => new Item360MovementDto(
                t.Id, t.Type, InventoryTransaction.IsInbound(t.Type), t.WarehouseId, warehouses[t.WarehouseId].Code,
                t.Quantity, t.LotNumber, t.ReferenceNumber, t.ReasonCode, t.UnitCost, t.CreatedAt))
            .ToList();

        // Suppliers: the catalogue rows, with the last receipt cost from the ledger per supplier.
        var supplierRows = await dbContext.SupplierItems.AsNoTracking()
            .Where(s => s.ItemId == request.ItemId)
            .Select(s => new
            {
                s.SupplierId,
                Supplier = dbContext.Suppliers.Where(x => x.Id == s.SupplierId).Select(x => new { x.Code, x.Name }).FirstOrDefault(),
                s.IsPreferred,
                s.IsApproved,
                s.LeadTimeDays,
                s.LastPrice,
                s.Currency,
                s.LastPriceEffectiveDate,
            })
            .ToListAsync(cancellationToken);
        // The last receipts of the item, newest first and bounded; the newest per supplier is picked in memory.
        var lastReceipts = await Item360Reader.RecentReceiptsQuery(dbContext, request.ItemId, warehouseIds)
            .ToListAsync(cancellationToken);
        var lastReceiptBySupplier = lastReceipts.GroupBy(r => r.SupplierId).ToDictionary(g => g.Key, g => g.First());
        var supplierDtos = supplierRows
            .Select(s =>
            {
                var receipt = lastReceiptBySupplier.GetValueOrDefault(s.SupplierId);
                return new Item360SupplierDto(
                    s.SupplierId, s.Supplier?.Code ?? string.Empty, s.Supplier?.Name ?? string.Empty,
                    s.IsPreferred, s.IsApproved, s.LeadTimeDays, s.LastPrice, s.Currency, s.LastPriceEffectiveDate,
                    receipt?.UnitCost, receipt?.ReceivedAt);
            })
            .OrderByDescending(s => s.IsPreferred).ThenBy(s => s.SupplierName)
            .ToList();

        // Cover and par levels per warehouse in scope.
        var cover = await StockCoverReader.ReadAsync(dbContext, warehouseIds, [request.ItemId], StockCoverReader.DefaultWindowDays, now, cancellationToken);
        var parLevels = await dbContext.StockParLevels.AsNoTracking()
            .Where(p => p.ItemId == request.ItemId && p.IsActive && p.LocationId == null && warehouseIds.Contains(p.WarehouseId))
            .Select(p => new { p.WarehouseId, p.ReorderPoint, p.ParQuantity, p.SafetyStock })
            .ToListAsync(cancellationToken);
        var parByWarehouse = parLevels.ToDictionary(p => p.WarehouseId);
        var coverDtos = cover
            .Select(c =>
            {
                var par = parByWarehouse.GetValueOrDefault(c.WarehouseId);
                return new Item360CoverDto(
                    c.WarehouseId, warehouses[c.WarehouseId].Code, c.OnHand, c.AverageDailyConsumption, c.CoverDays,
                    c.SupplierLeadTimeDays, c.Status, par?.ReorderPoint, par?.ParQuantity, par?.SafetyStock);
            })
            .OrderBy(c => c.WarehouseCode)
            .ToList();

        // Open documents: purchase-order lines still to arrive, and announced shipments.
        var openOrderLines = await Item360Reader.OpenPurchaseOrderLinesQuery(dbContext, request.ItemId, warehouseIds)
            .ToListAsync(cancellationToken);
        var announced = await Item360Reader.AnnouncedShipmentLinesQuery(dbContext, request.ItemId, warehouseIds)
            .ToListAsync(cancellationToken);
        var documentDtos = openOrderLines
            .Select(l => new Item360DocumentDto(
                "purchase-order", l.PurchaseOrderId, l.Number, l.Status.ToString(), l.WarehouseId, warehouses[l.WarehouseId].Code,
                l.OrderedQuantity, Math.Max(0, l.OrderedQuantity - l.ReceivedQuantity), null, $"/inventory/purchase-orders/{l.PurchaseOrderId}"))
            .Concat(announced.Select(a => new Item360DocumentDto(
                "asn", a.AsnId, a.Number, a.Status.ToString(), a.WarehouseId, warehouses[a.WarehouseId].Code,
                a.AnnouncedQuantity, a.AnnouncedQuantity, a.ExpectedArrivalDate, $"/inventory/asns/{a.AsnId}")))
            .OrderBy(d => d.ExpectedDate ?? DateOnly.MaxValue).ThenBy(d => d.Number)
            .ToList();

        // Recalls: a safety notice is estate-wide, never facility-scoped.
        var recalls = await dbContext.ProductRecalls.AsNoTracking()
            .Where(r => r.ItemId == request.ItemId)
            .Select(r => new Item360RecallDto(
                r.Id, r.Number, r.Classification, r.Status, r.Reason, r.AnnouncedAt,
                dbContext.ProductRecallLots.Count(x => x.ProductRecallId == r.Id)))
            .ToListAsync(cancellationToken);
        var recallDtos = recalls.OrderByDescending(r => r.Status == ProductRecallStatus.Active).ThenByDescending(r => r.AnnouncedAt).ToList();

        var summary = new Item360SummaryDto(
            balanceDtos.Sum(b => b.QuantityOnHand),
            balanceDtos.Where(b => b.StockStatus == StockStatus.Available).Sum(b => b.QuantityOnHand),
            balanceDtos.Where(b => b.StockStatus == StockStatus.Quarantine).Sum(b => b.QuantityOnHand),
            balanceDtos.Select(b => b.WarehouseId).Distinct().Count(),
            lotDtos.Count,
            lotDtos.Count(l => l.QuantityOnHand > 0 && l.ExpiryDate is { } e && e <= expiryCutoff),
            recallDtos.Count(r => r.Status == ProductRecallStatus.Active),
            documentDtos.Count,
            movementDtos.Count > 0 ? movementDtos.Max(m => m.OccurredAt) : null);

        var etag = Item360Reader.ComputeETag(
            item.Id, movementDtos.Count > 0 ? movementDtos[0].Id : Guid.Empty, summary.TotalOnHand,
            lotDtos.Count, documentDtos.Count, recallDtos.Count, supplierDtos.Count);

        return Result.Success(new Item360Dto(
            item, summary, balanceDtos, lotDtos, movementDtos, supplierDtos, coverDtos, documentDtos, recallDtos, etag, now));
    }
}

/// <summary>The grouped reads, exposed so the shape test can print their SQL.</summary>
public static class Item360Reader
{
    public sealed record BalanceRow(Guid WarehouseId, Guid? LocationId, StockStatus StockStatus, decimal QuantityOnHand);

    public sealed record LotRow(Guid Id, string LotNumber, DateOnly? ExpiryDate, bool IsRecallBlocked, decimal QuantityOnHand, int WarehouseCount);

    public sealed record LastReceiptRow(Guid SupplierId, decimal? UnitCost, DateTimeOffset ReceivedAt);

    public sealed record OpenOrderLineRow(Guid PurchaseOrderId, string Number, PurchaseOrderStatus Status, Guid WarehouseId, decimal OrderedQuantity, decimal ReceivedQuantity);

    public sealed record AnnouncedLineRow(Guid AsnId, string Number, AdvanceShippingNoticeStatus Status, Guid WarehouseId, decimal AnnouncedQuantity, DateOnly ExpectedArrivalDate);

    /// <summary>Stock by warehouse, location and status -- a GROUP BY over the balances, never the rows.</summary>
    public static IQueryable<BalanceRow> BalancesQuery(IApplicationDbContext dbContext, Guid itemId, IReadOnlyList<Guid> warehouseIds) =>
        dbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == itemId && warehouseIds.Contains(b.WarehouseId) && b.QuantityOnHand != 0)
            .GroupBy(b => new { b.WarehouseId, b.LocationId, b.StockStatus })
            .Select(g => new BalanceRow(g.Key.WarehouseId, g.Key.LocationId, g.Key.StockStatus, g.Sum(b => b.QuantityOnHand)));

    /// <summary>Every lot of the item with its stock in scope folded in as one correlated sum.</summary>
    public static IQueryable<LotRow> LotsQuery(IApplicationDbContext dbContext, Guid itemId, IReadOnlyList<Guid> warehouseIds) =>
        dbContext.StockLots.AsNoTracking()
            .Where(l => l.ItemId == itemId)
            .Select(l => new LotRow(
                l.Id,
                l.LotNumber,
                l.ExpiryDate,
                l.IsRecallBlocked,
                dbContext.StockBalances
                    .Where(b => b.StockLotId == l.Id && warehouseIds.Contains(b.WarehouseId))
                    .Sum(b => (decimal?)b.QuantityOnHand) ?? 0m,
                dbContext.StockBalances
                    .Where(b => b.StockLotId == l.Id && warehouseIds.Contains(b.WarehouseId) && b.QuantityOnHand > 0)
                    .Select(b => b.WarehouseId).Distinct().Count()));

    /// <summary>How many receipts back the "last receipt per supplier" looks; a supplier not seen in that many is shown without one.</summary>
    public const int RecentReceiptWindow = 100;

    /// <summary>The item's latest receipts by the time-ordered id, with the supplier folded in from the order (no APPLY, so it translates everywhere).</summary>
    public static IQueryable<LastReceiptRow> RecentReceiptsQuery(IApplicationDbContext dbContext, Guid itemId, IReadOnlyList<Guid> warehouseIds) =>
        dbContext.GoodsReceipts.AsNoTracking()
            .Where(r => warehouseIds.Contains(r.WarehouseId) && r.Status != GoodsReceiptStatus.Voided && r.Lines.Any(l => l.ItemId == itemId))
            .OrderByDescending(r => r.Id)
            .Take(RecentReceiptWindow)
            .Select(r => new LastReceiptRow(
                dbContext.PurchaseOrders.Where(po => po.Id == r.PurchaseOrderId).Select(po => po.SupplierId).FirstOrDefault(),
                r.Lines.Where(l => l.ItemId == itemId).Select(l => l.UnitCost).FirstOrDefault(),
                r.ReceivedAt));

    public static IQueryable<OpenOrderLineRow> OpenPurchaseOrderLinesQuery(IApplicationDbContext dbContext, Guid itemId, IReadOnlyList<Guid> warehouseIds) =>
        dbContext.PurchaseOrders.AsNoTracking()
            .Where(po => warehouseIds.Contains(po.WarehouseId)
                         && (po.Status == PurchaseOrderStatus.Approved || po.Status == PurchaseOrderStatus.PartiallyReceived))
            .SelectMany(po => po.Lines.Where(l => l.ItemId == itemId && l.OrderedQuantity > l.ReceivedQuantity)
                .Select(l => new OpenOrderLineRow(po.Id, po.Number, po.Status, po.WarehouseId, l.OrderedQuantity, l.ReceivedQuantity)));

    public static IQueryable<AnnouncedLineRow> AnnouncedShipmentLinesQuery(IApplicationDbContext dbContext, Guid itemId, IReadOnlyList<Guid> warehouseIds) =>
        dbContext.AdvanceShippingNoticeLines.AsNoTracking()
            .Where(l => l.ItemId == itemId)
            .Join(
                dbContext.AdvanceShippingNotices.Where(a => a.Status == AdvanceShippingNoticeStatus.Announced && warehouseIds.Contains(a.WarehouseId)),
                l => l.AdvanceShippingNoticeId,
                a => a.Id,
                (l, a) => new AnnouncedLineRow(a.Id, a.Number, a.Status, a.WarehouseId, l.AnnouncedQuantity, a.ExpectedArrivalDate));

    /// <summary>A weak validator: the parts that change, hashed. Same inputs, same tag, so a client can ask "still this?".</summary>
    public static string ComputeETag(params object[] parts)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("|", parts.Select(p => p.ToString()))));
        return "W/\"" + Convert.ToHexString(bytes)[..16].ToLowerInvariant() + "\"";
    }
}
