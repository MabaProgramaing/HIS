using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Search;

/// <summary>
/// Inventory's contribution to the palette (HIS-063): items by code, name, barcode or GTIN; lots by
/// number; purchase orders and goods receipts by document number; suppliers by code or name. Each is
/// an escaped LIKE on lower-cased columns (inlined in each lambda: EF cannot translate a helper) -- it translates on Postgres and on the SQLite the tests use, and a
/// trigram index can be added underneath later without changing a query. Routes are absolute so the
/// pharmacy shell can open an inventory hit too.
/// </summary>
internal static class InventorySearch
{
    internal const string Module = "inventory";
}

public sealed class ItemSearchProvider(IApplicationDbContext dbContext) : ISearchProvider
{
    public string Module => InventorySearch.Module;

    public string Type => "item";

    public string PermissionCode => "inventory:items:read";

    public async Task<IReadOnlyList<SearchHitDto>> SearchAsync(string term, Guid? facilityId, int limit, CancellationToken cancellationToken)
    {
        var pattern = SearchScoring.Pattern(term);

        var rows = await dbContext.Items.AsNoTracking()
            .Where(i => EF.Functions.Like(i.Code.ToLower(), pattern, "\\")
                        || EF.Functions.Like(i.Name.ToLower(), pattern, "\\")
                        || (i.ArabicName != null && EF.Functions.Like(i.ArabicName.ToLower(), pattern, "\\"))
                        || (i.Barcode != null && EF.Functions.Like(i.Barcode.ToLower(), pattern, "\\"))
                        || (i.Gtin != null && EF.Functions.Like(i.Gtin.ToLower(), pattern, "\\")))
            .OrderByDescending(i => i.IsActive)
            .Take(limit * 3)
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName, i.Barcode, i.Gtin, i.IsActive })
            .ToListAsync(cancellationToken);

        return rows.Select(i => new SearchHitDto(
            Type, i.Id, $"{i.Code} — {i.Name}",
            i.IsActive ? i.Gtin ?? i.Barcode : "Inactive",
            $"/inventory/items/{i.Id}/360",
            SearchScoring.Score(term, i.Code, i.Gtin, i.Barcode, i.Name, i.ArabicName) - (i.IsActive ? 0 : 5))).ToList();
    }
}

public sealed class StockLotSearchProvider(IApplicationDbContext dbContext) : ISearchProvider
{
    public string Module => InventorySearch.Module;

    public string Type => "lot";

    public string PermissionCode => "inventory:stock-lots:read";

    public async Task<IReadOnlyList<SearchHitDto>> SearchAsync(string term, Guid? facilityId, int limit, CancellationToken cancellationToken)
    {
        var pattern = SearchScoring.Pattern(term);

        // A lot is in a facility through the balances that hold it; a lot with no stock anywhere the
        // caller may see is not theirs to find.
        var lots = dbContext.StockLots.AsNoTracking().Where(l => EF.Functions.Like(l.LotNumber.ToLower(), pattern, "\\"));

        if (facilityId is { } id)
        {
            var warehouseIds = dbContext.Warehouses.Where(w => w.FacilityId == id).Select(w => w.Id);
            lots = lots.Where(l => dbContext.StockBalances.Any(b => b.StockLotId == l.Id && warehouseIds.Contains(b.WarehouseId)));
        }

        var rows = await lots
            .Take(limit * 3)
            .Select(l => new
            {
                l.Id,
                l.LotNumber,
                l.ItemId,
                l.ExpiryDate,
                Item = dbContext.Items.Where(i => i.Id == l.ItemId).Select(i => new { i.Code, i.Name }).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return rows.Select(l => new SearchHitDto(
            Type, l.Id, $"{l.LotNumber} — {l.Item?.Code} {l.Item?.Name}".Trim(),
            l.ExpiryDate is { } expiry ? $"Expires {expiry:yyyy-MM-dd}" : null,
            $"/inventory/items/{l.ItemId}/360?lot={Uri.EscapeDataString(l.LotNumber)}",
            SearchScoring.Score(term, l.LotNumber))).ToList();
    }
}

public sealed class PurchaseOrderSearchProvider(IApplicationDbContext dbContext) : ISearchProvider
{
    public string Module => InventorySearch.Module;

    public string Type => "purchase-order";

    public string PermissionCode => "inventory:purchase-orders:read";

    public async Task<IReadOnlyList<SearchHitDto>> SearchAsync(string term, Guid? facilityId, int limit, CancellationToken cancellationToken)
    {
        var pattern = SearchScoring.Pattern(term);

        var rows = await dbContext.PurchaseOrders.AsNoTracking()
            .InFacility(dbContext, facilityId, po => po.WarehouseId)
            .Where(po => EF.Functions.Like(po.Number.ToLower(), pattern, "\\"))
            .Take(limit * 3)
            .Select(po => new
            {
                po.Id,
                po.Number,
                po.Status,
                Supplier = dbContext.Suppliers.Where(s => s.Id == po.SupplierId).Select(s => s.Name).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return rows.Select(po => new SearchHitDto(
            Type, po.Id, po.Number, $"{po.Status} · {po.Supplier}",
            $"/inventory/purchase-orders/{po.Id}",
            SearchScoring.Score(term, po.Number))).ToList();
    }
}

public sealed class GoodsReceiptSearchProvider(IApplicationDbContext dbContext) : ISearchProvider
{
    public string Module => InventorySearch.Module;

    public string Type => "goods-receipt";

    public string PermissionCode => "inventory:goods-receipts:read";

    public async Task<IReadOnlyList<SearchHitDto>> SearchAsync(string term, Guid? facilityId, int limit, CancellationToken cancellationToken)
    {
        var pattern = SearchScoring.Pattern(term);

        var rows = await dbContext.GoodsReceipts.AsNoTracking()
            .InFacility(dbContext, facilityId, r => r.WarehouseId)
            .Where(r => EF.Functions.Like(r.Number.ToLower(), pattern, "\\") || (r.DeliveryNoteNumber != null && EF.Functions.Like(r.DeliveryNoteNumber.ToLower(), pattern, "\\")))
            .Take(limit * 3)
            .Select(r => new
            {
                r.Id,
                r.Number,
                r.Status,
                r.DeliveryNoteNumber,
                PurchaseOrder = dbContext.PurchaseOrders.Where(po => po.Id == r.PurchaseOrderId).Select(po => po.Number).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new SearchHitDto(
            Type, r.Id, r.Number, $"{r.Status} · {r.PurchaseOrder}" + (r.DeliveryNoteNumber is null ? "" : $" · DN {r.DeliveryNoteNumber}"),
            $"/inventory/goods-receipts/{r.Id}",
            SearchScoring.Score(term, r.Number, r.DeliveryNoteNumber))).ToList();
    }
}

public sealed class SupplierSearchProvider(IApplicationDbContext dbContext) : ISearchProvider
{
    public string Module => InventorySearch.Module;

    public string Type => "supplier";

    public string PermissionCode => "inventory:suppliers:read";

    public async Task<IReadOnlyList<SearchHitDto>> SearchAsync(string term, Guid? facilityId, int limit, CancellationToken cancellationToken)
    {
        var pattern = SearchScoring.Pattern(term);

        var rows = await dbContext.Suppliers.AsNoTracking()
            .Where(s => EF.Functions.Like(s.Code.ToLower(), pattern, "\\")
                        || EF.Functions.Like(s.Name.ToLower(), pattern, "\\")
                        || (s.ArabicName != null && EF.Functions.Like(s.ArabicName.ToLower(), pattern, "\\")))
            .OrderByDescending(s => s.IsActive)
            .Take(limit * 3)
            .Select(s => new { s.Id, s.Code, s.Name, s.ArabicName, s.IsActive })
            .ToListAsync(cancellationToken);

        return rows.Select(s => new SearchHitDto(
            Type, s.Id, $"{s.Code} — {s.Name}", s.IsActive ? s.ArabicName : "Inactive",
            $"/inventory/suppliers/{s.Id}/catalog",
            SearchScoring.Score(term, s.Code, s.Name, s.ArabicName) - (s.IsActive ? 0 : 5))).ToList();
    }
}
