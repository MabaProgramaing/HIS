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
        var equipmentAfterFirst = await _fixture.DbContext.EquipmentUnits.CountAsync();
        var assignmentsAfterFirst = await _fixture.DbContext.EquipmentAssignments.CountAsync();

        await InventorySeeder.SeedAsync(_fixture.DbContext);

        Assert.Equal(itemsAfterFirst, await _fixture.DbContext.Items.CountAsync());
        Assert.Equal(txAfterFirst, await _fixture.DbContext.InventoryTransactions.CountAsync());
        // The asset tag is the natural key here, and a second open assignment per unit would
        // violate the filtered unique index rather than merely duplicating a row.
        Assert.Equal(equipmentAfterFirst, await _fixture.DbContext.EquipmentUnits.CountAsync());
        Assert.Equal(assignmentsAfterFirst, await _fixture.DbContext.EquipmentAssignments.CountAsync());
    }

    /// <summary>
    /// The equipment register is the one part of inventory where the rows are things rather than
    /// quantities, so what is asserted is the identity: every unit hangs off a catalogue item the
    /// register will actually accept, carries its own tag and serial, and names the supplier that
    /// sold it.
    /// </summary>
    [RequiresPostgresFact]
    public async Task SeedAsync_RegistersIndividuallyIdentifiedEquipment()
    {
        await InventorySeeder.SeedAsync(_fixture.DbContext);

        var units = await _fixture.DbContext.EquipmentUnits.ToListAsync();
        Assert.NotEmpty(units);

        var tags = units.Select(u => u.AssetTag).ToList();
        Assert.Equal(tags.Count, tags.Distinct().Count());
        Assert.All(units, u => Assert.False(string.IsNullOrWhiteSpace(u.SerialNumber)));
        Assert.All(units, u => Assert.NotNull(u.SupplierId));

        // RegisterEquipmentUnit refuses anything else, so seeded data that is not one of these two
        // types would be data the application itself would never have let in.
        var typesById = await _fixture.DbContext.Items.ToDictionaryAsync(i => i.Id, i => i.Type);
        Assert.All(units, u => Assert.True(
            typesById[u.ItemId] is ItemType.DeviceAsset or ItemType.SparePart,
            $"{u.AssetTag} is registered against an item of type {typesById[u.ItemId]}"));

        // Several of one model: six infusion pumps sharing one catalogue row is the whole reason
        // equipment is identified rather than counted.
        Assert.Contains(units.GroupBy(u => u.ItemId), group => group.Count() > 1);

        // A spread of statuses, so the list and its status filter open with something to show.
        Assert.True(units.Select(u => u.Status).Distinct().Count() > 1);

        // Something inside the warranty lookahead, so that sweep is not demonstrated on an empty list.
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        Assert.Contains(units, u =>
            u.WarrantyExpiresOn is not null &&
            u.WarrantyExpiresOn > today &&
            u.WarrantyExpiresOn <= today.AddDays(90));
    }

    /// <summary>
    /// Custody is only claimed for what is actually usable. A retired or lost machine with an open
    /// assignment would be the register disagreeing with the shelf.
    /// </summary>
    [RequiresPostgresFact]
    public async Task SeedAsync_OpensCustodyOnlyForEquipmentThatIsInService()
    {
        await InventorySeeder.SeedAsync(_fixture.DbContext);

        var openAssignments = await _fixture.DbContext.EquipmentAssignments
            .Where(a => a.ReleasedAt == null)
            .ToListAsync();

        Assert.NotEmpty(openAssignments);

        var unitsById = await _fixture.DbContext.EquipmentUnits.ToDictionaryAsync(u => u.Id, u => u);

        Assert.All(openAssignments, a => Assert.True(
            unitsById[a.EquipmentUnitId].IsAvailableForUse,
            $"{unitsById[a.EquipmentUnitId].AssetTag} is {unitsById[a.EquipmentUnitId].Status} but still in somebody's custody"));

        Assert.All(openAssignments, a => Assert.NotNull(a.CustodianUserId));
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
