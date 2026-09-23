using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Persistence.Seed;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory;

public class InventorySeederTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();

    [RequiresPostgresFact]
    public async Task SeedAsync_PopulatesCatalogWithArabicNames()
    {
        await InventorySeeder.SeedAsync(_fixture.DbContext);

        Assert.NotEmpty(await _fixture.DbContext.UnitsOfMeasure.ToListAsync());
        Assert.NotEmpty(await _fixture.DbContext.ItemCategories.ToListAsync());
        Assert.NotEmpty(await _fixture.DbContext.ItemTags.ToListAsync());
        Assert.NotEmpty(await _fixture.DbContext.Suppliers.ToListAsync());
        Assert.NotEmpty(await _fixture.DbContext.WarehouseLocations.ToListAsync());

        var items = await _fixture.DbContext.Items.ToListAsync();
        Assert.True(items.Count >= 20);
        Assert.All(items, i => Assert.False(string.IsNullOrWhiteSpace(i.ArabicName)));

        Assert.All(await _fixture.DbContext.Warehouses.ToListAsync(), w => Assert.False(string.IsNullOrWhiteSpace(w.ArabicName)));
        Assert.All(await _fixture.DbContext.Suppliers.ToListAsync(), s => Assert.False(string.IsNullOrWhiteSpace(s.ArabicName)));
    }

    [RequiresPostgresFact]
    public async Task SeedAsync_PostsOneOpeningBalancePerItemInMainStore()
    {
        await InventorySeeder.SeedAsync(_fixture.DbContext);

        var mainWarehouseId = await _fixture.DbContext.Warehouses.Where(w => w.Code == "MAIN").Select(w => w.Id).SingleAsync();
        var openingRows = await _fixture.DbContext.InventoryTransactions
            .Where(t => t.Type == InventoryTransactionType.OpeningBalance && t.WarehouseId == mainWarehouseId)
            .ToListAsync();

        var itemCount = await _fixture.DbContext.Items.CountAsync();
        Assert.Equal(itemCount, openingRows.Count);
        Assert.All(openingRows, r => Assert.True(r.Quantity > 0));
    }

    [RequiresPostgresFact]
    public async Task SeedAsync_IsIdempotent()
    {
        await InventorySeeder.SeedAsync(_fixture.DbContext);
        var itemsAfterFirst = await _fixture.DbContext.Items.CountAsync();
        var txAfterFirst = await _fixture.DbContext.InventoryTransactions.CountAsync();

        await InventorySeeder.SeedAsync(_fixture.DbContext);

        Assert.Equal(itemsAfterFirst, await _fixture.DbContext.Items.CountAsync());
        Assert.Equal(txAfterFirst, await _fixture.DbContext.InventoryTransactions.CountAsync());
    }

    [RequiresPostgresFact]
    public async Task SeedAsync_CreatesFullyReceivedPurchaseOrdersWithCostedReceiptLines()
    {
        await InventorySeeder.SeedAsync(_fixture.DbContext);

        var purchaseOrders = await _fixture.DbContext.PurchaseOrders.Include(p => p.Lines).ToListAsync();
        Assert.NotEmpty(purchaseOrders);
        Assert.All(purchaseOrders, po => Assert.Equal(PurchaseOrderStatus.Received, po.Status));

        var receiptLines = await _fixture.DbContext.GoodsReceiptLines.ToListAsync();
        Assert.NotEmpty(receiptLines);
        Assert.All(receiptLines, l => Assert.NotNull(l.UnitCost));

        // Every receipt line must have a matching Receipt ledger transaction so stock balance and
        // the valuation report agree.
        var receiptTxCount = await _fixture.DbContext.InventoryTransactions
            .CountAsync(t => t.Type == InventoryTransactionType.Receipt);
        Assert.Equal(receiptLines.Count, receiptTxCount);
    }

    [RequiresPostgresFact]
    public async Task SeedAsync_LeavesSomeItemsBelowReorderPointForTheShortageReport()
    {
        await InventorySeeder.SeedAsync(_fixture.DbContext);

        var mainWarehouseId = await _fixture.DbContext.Warehouses.Where(w => w.Code == "MAIN").Select(w => w.Id).SingleAsync();

        var balances = await _fixture.DbContext.InventoryTransactions
            .Where(t => t.WarehouseId == mainWarehouseId)
            .GroupBy(t => t.ItemId)
            .Select(g => new { ItemId = g.Key, OnHand = g.Sum(t => t.Quantity) })
            .ToListAsync();

        var itemsByThreshold = await _fixture.DbContext.Items
            .Where(i => i.MinQuantity != null)
            .ToDictionaryAsync(i => i.Id, i => i.MinQuantity!.Value);

        var belowThreshold = balances.Count(b =>
            itemsByThreshold.TryGetValue(b.ItemId, out var min) && b.OnHand <= min);

        Assert.True(belowThreshold > 0, "expected at least one seeded item to be at/below its reorder point");
    }

    /// <summary>
    /// The recall, disposal and consignment seeders all pick their subject from whatever stock the
    /// earlier seeders left on the shelf, and each one changes what the next one sees. This asserts
    /// they all still find something rather than silently no-opping past each other.
    /// </summary>
    [RequiresPostgresFact]
    public async Task SeedAsync_ProducesTheControlDocumentsThatDependOnSeededStock()
    {
        await InventorySeeder.SeedAsync(_fixture.DbContext);

        Assert.True(await _fixture.DbContext.ReturnTransactions.AnyAsync(), "expected seeded returns");
        Assert.True(await _fixture.DbContext.DisposalRequests.AnyAsync(), "expected seeded disposal requests");
        Assert.True(await _fixture.DbContext.ProductRecalls.AnyAsync(), "expected a seeded recall");
        Assert.True(await _fixture.DbContext.ConsignmentAgreements.AnyAsync(), "expected a seeded consignment agreement");

        // The consigned batch must not be the recalled one -- the two seeders draw from the same shelf.
        var consignedLots = await _fixture.DbContext.StockLots
            .Where(l => l.ConsignmentAgreementId != null)
            .Select(l => new { l.Id, l.IsRecallBlocked })
            .ToListAsync();

        Assert.NotEmpty(consignedLots);
        Assert.All(consignedLots, l => Assert.False(l.IsRecallBlocked));
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();
}
