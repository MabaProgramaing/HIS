using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Consignment;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Consignment;

/// <summary>
/// Covers the point of the whole arrangement (spec §22): the supplier's stock is on our shelf and
/// costs us nothing until it is used, and consumption is what transfers ownership and creates the
/// payable — at the price that applied when it was used, not the price when someone gets round to
/// invoicing.
/// </summary>
public class ConsignmentTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    private readonly Guid _itemId;
    private readonly Guid _otherItemId;
    private readonly Guid _warehouseId;
    private readonly Guid _supplierId;

    public ConsignmentTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var otherItem = Item.Create("ITEM2", "Item Two", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var supplier = Supplier.Create("SUP1", "Supplier One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.AddRange(item, otherItem);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.Suppliers.Add(supplier);
        _fixture.DbContext.SaveChanges();

        _itemId = item.Id;
        _otherItemId = otherItem.Id;
        _warehouseId = warehouse.Id;
        _supplierId = supplier.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateConsignmentAgreementCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator);

    private AddConsignmentLineCommandHandler AddLineHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext);

    private ActivateConsignmentAgreementCommandHandler ActivateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock);

    private TerminateConsignmentAgreementCommandHandler TerminateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock);

    private MarkLotConsignedCommandHandler ConsignLotHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock);

    private RecordConsignmentConsumptionCommandHandler ConsumeHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock);

    /// <summary>Creates an active agreement covering the main item at the given price.</summary>
    private async Task<Guid> ActiveAgreementAsync(
        decimal unitPrice = 25m,
        ConsignmentModel model = ConsignmentModel.Consignment,
        decimal? reorderPoint = null,
        decimal? targetQuantity = null)
    {
        var created = await CreateHandler().Handle(
            new CreateConsignmentAgreementCommand(
                _supplierId, _warehouseId, model, new DateOnly(2026, 1, 1), SettlementDays: 30),
            CancellationToken.None);
        Assert.True(created.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var line = await AddLineHandler().Handle(
            new AddConsignmentLineCommand(created.Value, _itemId, unitPrice, "JOD", targetQuantity, reorderPoint),
            CancellationToken.None);
        Assert.True(line.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var activated = await ActivateHandler().Handle(
            new ActivateConsignmentAgreementCommand(created.Value), CancellationToken.None);
        Assert.True(activated.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return created.Value;
    }

    /// <summary>Receives a batch into stock and consigns it under the agreement.</summary>
    private async Task<Guid> ReceiveConsignedLotAsync(Guid agreementId, string lotNumber, decimal quantity)
    {
        var lot = StockLot.Create(_itemId, lotNumber, expiryDate: new DateOnly(2030, 1, 1));
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();

        var receipt = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, _itemId, _warehouseId, quantity,
            lotNumber: lotNumber, stockLotId: lot.Id, stockStatus: StockStatus.Available);

        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(receipt, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, receipt, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var consigned = await ConsignLotHandler().Handle(
            new MarkLotConsignedCommand(lot.Id, agreementId), CancellationToken.None);
        Assert.True(consigned.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return lot.Id;
    }

    [Fact]
    public async Task ConsignedStock_IsOnHandAndPickableLikeAnyOtherStock()
    {
        var agreementId = await ActiveAgreementAsync();
        await ReceiveConsignedLotAsync(agreementId, "LOT-A", 10m);

        // Possession is ours even though ownership is not: the stock counts as available.
        var available = await _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == _itemId && b.StockStatus == StockStatus.Available)
            .SumAsync(b => b.QuantityOnHand);

        Assert.Equal(10m, available);
    }

    [Fact]
    public async Task Activate_IsRefusedWithNoItemsOnTheAgreement()
    {
        var created = await CreateHandler().Handle(
            new CreateConsignmentAgreementCommand(
                _supplierId, _warehouseId, ConsignmentModel.Consignment, new DateOnly(2026, 1, 1)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ActivateHandler().Handle(
            new ActivateConsignmentAgreementCommand(created.Value), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Consignment.CannotActivate", result.FirstError.Code);
    }

    [Fact]
    public async Task ConsignLot_IsRefusedForAnItemNotOnTheAgreement()
    {
        var agreementId = await ActiveAgreementAsync();

        var lot = StockLot.Create(_otherItemId, "LOT-X", expiryDate: new DateOnly(2030, 1, 1));
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ConsignLotHandler().Handle(
            new MarkLotConsignedCommand(lot.Id, agreementId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Consignment.ItemNotOnAgreement", result.FirstError.Code);
    }

    [Fact]
    public async Task ConsignLot_IsRefusedUnderAnInactiveAgreement()
    {
        var created = await CreateHandler().Handle(
            new CreateConsignmentAgreementCommand(
                _supplierId, _warehouseId, ConsignmentModel.Consignment, new DateOnly(2026, 1, 1)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await AddLineHandler().Handle(
            new AddConsignmentLineCommand(created.Value, _itemId, 25m, "JOD"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var lot = StockLot.Create(_itemId, "LOT-A", expiryDate: new DateOnly(2030, 1, 1));
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // Still Draft -- never activated.
        var result = await ConsignLotHandler().Handle(
            new MarkLotConsignedCommand(lot.Id, created.Value), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Consignment.NotActive", result.FirstError.Code);
    }

    [Fact]
    public async Task Consumption_CreatesThePayableAtTheAgreementPrice()
    {
        var agreementId = await ActiveAgreementAsync(unitPrice: 25m);
        var lotId = await ReceiveConsignedLotAsync(agreementId, "LOT-A", 10m);

        var result = await ConsumeHandler().Handle(
            new RecordConsignmentConsumptionCommand(lotId, 4m, _warehouseId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var consumption = await _fixture.DbContext.ConsignmentConsumptions.AsNoTracking()
            .SingleAsync(c => c.Id == result.Value);

        Assert.Equal(4m, consumption.Quantity);
        Assert.Equal(25m, consumption.UnitPrice);
        Assert.Equal(100m, consumption.TotalValue);
        Assert.Equal("JOD", consumption.CurrencyCode);
        Assert.Equal(ConsumedConsignmentStatus.PendingSettlement, consumption.Status);
    }

    [Fact]
    public async Task Consumption_FreezesThePriceAgainstLaterAgreementChanges()
    {
        var agreementId = await ActiveAgreementAsync(unitPrice: 25m);
        var lotId = await ReceiveConsignedLotAsync(agreementId, "LOT-A", 10m);

        var consumed = await ConsumeHandler().Handle(
            new RecordConsignmentConsumptionCommand(lotId, 2m, _warehouseId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        // The supplier raises the price afterwards.
        var line = await _fixture.DbContext.ConsignmentAgreementLines
            .SingleAsync(l => l.ConsignmentAgreementId == agreementId);
        line.UpdatePricing(40m, "JOD");
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var consumption = await _fixture.DbContext.ConsignmentConsumptions.AsNoTracking()
            .SingleAsync(c => c.Id == consumed.Value);

        // What was used at 25 is still owed at 25.
        Assert.Equal(25m, consumption.UnitPrice);
        Assert.Equal(50m, consumption.TotalValue);
    }

    [Fact]
    public async Task Consumption_IsRefusedForABatchThatIsNotConsigned()
    {
        await ActiveAgreementAsync();

        var lot = StockLot.Create(_itemId, "LOT-OWNED", expiryDate: new DateOnly(2030, 1, 1));
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ConsumeHandler().Handle(
            new RecordConsignmentConsumptionCommand(lot.Id, 1m, _warehouseId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Consignment.LotNotConsigned", result.FirstError.Code);
    }

    [Fact]
    public async Task PartialConsumption_LeavesTheRestOfTheBatchWithTheSupplier()
    {
        var agreementId = await ActiveAgreementAsync();
        var lotId = await ReceiveConsignedLotAsync(agreementId, "LOT-A", 10m);

        await ConsumeHandler().Handle(
            new RecordConsignmentConsumptionCommand(lotId, 3m, _warehouseId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var lot = await _fixture.DbContext.StockLots.AsNoTracking().SingleAsync(l => l.Id == lotId);
        Assert.True(lot.IsConsigned);
        Assert.Equal(agreementId, lot.ConsignmentAgreementId);
    }

    [Fact]
    public async Task BuyingTheBatchOutright_TransfersOwnershipOfTheWholeLot()
    {
        var agreementId = await ActiveAgreementAsync();
        var lotId = await ReceiveConsignedLotAsync(agreementId, "LOT-A", 10m);

        await ConsumeHandler().Handle(
            new RecordConsignmentConsumptionCommand(lotId, 10m, _warehouseId, TakeOwnershipOfLot: true),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var lot = await _fixture.DbContext.StockLots.AsNoTracking().SingleAsync(l => l.Id == lotId);
        Assert.False(lot.IsConsigned);
    }

    [Fact]
    public async Task Terminate_IsRefusedWhileTheSuppliersStockIsStillOnTheShelf()
    {
        var agreementId = await ActiveAgreementAsync();
        await ReceiveConsignedLotAsync(agreementId, "LOT-A", 10m);

        var result = await TerminateHandler().Handle(
            new TerminateConsignmentAgreementCommand(agreementId, "Contract ended."), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Consignment.StockStillOnShelf", result.FirstError.Code);
    }

    [Fact]
    public async Task Terminate_IsAllowedOnceTheShelfIsClear()
    {
        var agreementId = await ActiveAgreementAsync();
        var lotId = await ReceiveConsignedLotAsync(agreementId, "LOT-A", 10m);

        var issue = InventoryTransaction.Create(
            InventoryTransactionType.Issue, _itemId, _warehouseId, 10m,
            lotNumber: "LOT-A", stockLotId: lotId, stockStatus: StockStatus.Available);
        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(issue, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, issue, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await TerminateHandler().Handle(
            new TerminateConsignmentAgreementCommand(agreementId, "Contract ended."), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Settlement_RunsPendingThenInvoicedThenSettled()
    {
        var agreementId = await ActiveAgreementAsync();
        var lotId = await ReceiveConsignedLotAsync(agreementId, "LOT-A", 10m);

        var consumed = await ConsumeHandler().Handle(
            new RecordConsignmentConsumptionCommand(lotId, 2m, _warehouseId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var invoiced = await new InvoiceConsignmentConsumptionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new InvoiceConsignmentConsumptionCommand(consumed.Value, "SUP-INV-4471"), CancellationToken.None);
        Assert.True(invoiced.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var settled = await new SettleConsignmentConsumptionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new SettleConsignmentConsumptionCommand(consumed.Value), CancellationToken.None);
        Assert.True(settled.IsSuccess);

        var consumption = await _fixture.DbContext.ConsignmentConsumptions.AsNoTracking()
            .SingleAsync(c => c.Id == consumed.Value);
        Assert.Equal(ConsumedConsignmentStatus.Settled, consumption.Status);
        Assert.Equal("SUP-INV-4471", consumption.SupplierInvoiceReference);
        Assert.NotNull(consumption.SettledAt);
    }

    [Fact]
    public async Task Settle_IsRefusedBeforeInvoicing()
    {
        var agreementId = await ActiveAgreementAsync();
        var lotId = await ReceiveConsignedLotAsync(agreementId, "LOT-A", 10m);

        var consumed = await ConsumeHandler().Handle(
            new RecordConsignmentConsumptionCommand(lotId, 2m, _warehouseId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new SettleConsignmentConsumptionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new SettleConsignmentConsumptionCommand(consumed.Value), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Consignment.CannotSettle", result.FirstError.Code);
    }

    [Fact]
    public async Task Dispute_DoesNotUndoTheStockMovement()
    {
        var agreementId = await ActiveAgreementAsync();
        var lotId = await ReceiveConsignedLotAsync(agreementId, "LOT-A", 10m);

        var consumed = await ConsumeHandler().Handle(
            new RecordConsignmentConsumptionCommand(lotId, 2m, _warehouseId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new DisputeConsignmentConsumptionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new DisputeConsignmentConsumptionCommand(consumed.Value, "Price differs from the signed schedule."),
                CancellationToken.None);

        Assert.True(result.IsSuccess);

        var consumption = await _fixture.DbContext.ConsignmentConsumptions.AsNoTracking()
            .SingleAsync(c => c.Id == consumed.Value);

        // Disputed on price, but the goods were still used.
        Assert.Equal(ConsumedConsignmentStatus.Disputed, consumption.Status);
        Assert.Equal(2m, consumption.Quantity);
    }

    [Fact]
    public async Task Replenishment_SuggestsToppingUpToTargetForVmiAgreements()
    {
        var agreementId = await ActiveAgreementAsync(
            model: ConsignmentModel.VendorManagedInventory, reorderPoint: 8m, targetQuantity: 20m);
        await ReceiveConsignedLotAsync(agreementId, "LOT-A", 5m);

        var result = await new GetConsignmentReplenishmentQueryHandler(_fixture.DbContext, _clock)
            .Handle(new GetConsignmentReplenishmentQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var suggestion = Assert.Single(result.Value);
        Assert.Equal(5m, suggestion.QuantityOnShelf);
        Assert.Equal(15m, suggestion.SuggestedQuantity);
    }

    [Fact]
    public async Task Replenishment_IgnoresPlainConsignmentAgreements()
    {
        // Under plain consignment the hospital orders, so advising the supplier would misstate whose
        // job it is -- even with the levels breached.
        var agreementId = await ActiveAgreementAsync(
            model: ConsignmentModel.Consignment, reorderPoint: 8m, targetQuantity: 20m);
        await ReceiveConsignedLotAsync(agreementId, "LOT-A", 5m);

        var result = await new GetConsignmentReplenishmentQueryHandler(_fixture.DbContext, _clock)
            .Handle(new GetConsignmentReplenishmentQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task Replenishment_StaysQuietWhileStockIsAboveTheReorderPoint()
    {
        var agreementId = await ActiveAgreementAsync(
            model: ConsignmentModel.VendorManagedInventory, reorderPoint: 3m, targetQuantity: 20m);
        await ReceiveConsignedLotAsync(agreementId, "LOT-A", 10m);

        var result = await new GetConsignmentReplenishmentQueryHandler(_fixture.DbContext, _clock)
            .Handle(new GetConsignmentReplenishmentQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task AgreementLines_ReportWhatIsActuallyOnTheShelf()
    {
        var agreementId = await ActiveAgreementAsync();
        await ReceiveConsignedLotAsync(agreementId, "LOT-A", 6m);
        await ReceiveConsignedLotAsync(agreementId, "LOT-B", 4m);

        var result = await new GetConsignmentAgreementLinesQueryHandler(_fixture.DbContext)
            .Handle(new GetConsignmentAgreementLinesQuery(agreementId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var line = Assert.Single(result.Value);
        Assert.Equal(10m, line.QuantityOnShelf);
    }

    [Fact]
    public async Task AddLine_RefusesTheSameItemTwice()
    {
        var agreementId = await ActiveAgreementAsync();

        var result = await AddLineHandler().Handle(
            new AddConsignmentLineCommand(agreementId, _itemId, 30m, "JOD"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Consignment.CannotAddLine", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
