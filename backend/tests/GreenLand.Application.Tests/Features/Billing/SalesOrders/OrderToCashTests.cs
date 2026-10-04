using GreenLand.Application.Features.Billing.Quotations;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CancelSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;
using GreenLand.Application.Features.Billing.SalesOrders;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.SalesOrders;

/// <summary>
/// The Quote → Order → Reserve → Deliver → Invoice pipeline (spec §16, §126, §187) against a real SQLite
/// database: real stock buckets move, and the invoices drafted from orders carry the order's figures.
/// </summary>
public class OrderToCashTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 3, 2);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 3, 2, 9, 0, 0, TimeSpan.Zero));
    private readonly FakeCurrentUserService _user = new() { UserId = Guid.NewGuid() };

    private readonly Guid _customerId;
    private readonly Guid _itemId;
    private readonly Guid _warehouseId;
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _vatId;

    public OrderToCashTests()
    {
        var db = _fixture.DbContext;

        var customer = Customer.Create("CUST1", "Acme Clinics", null, 0m, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "March", new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var vatPayable = Account.Create("2300", "VAT Payable", AccountType.Liability, isPostingAccount: true);
        var vat = TaxCode.Create("VAT15", "Standard VAT", 15m, new DateOnly(2026, 1, 1), null);

        var category = ItemCategory.Create("CAT1", "Consumables");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("GLOVE", "Surgical gloves", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH1", "Main store");

        db.Customers.Add(customer);
        db.FiscalYears.Add(fiscalYear);
        db.FiscalPeriods.Add(fiscalPeriod);
        db.Accounts.AddRange(receivable, revenue, vatPayable);
        db.TaxCodes.Add(vat);
        db.PostingRules.Add(PostingRule.Create(PostingRuleEvents.SalesInvoicePosted, receivable.Id, revenue.Id, vatPayable.Id));
        db.ItemCategories.Add(category);
        db.UnitsOfMeasure.Add(uom);
        db.Items.Add(item);
        db.Warehouses.Add(warehouse);
        db.SaveChanges();

        _customerId = customer.Id;
        _itemId = item.Id;
        _warehouseId = warehouse.Id;
        _fiscalPeriodId = fiscalPeriod.Id;
        _vatId = vat.Id;

        db.ChangeTracker.Clear();
    }

    public void Dispose() => _fixture.Dispose();

    // ---- helpers ------------------------------------------------------------------------------------

    private async Task StockOnHandAsync(decimal quantity)
    {
        var receipt = InventoryTransaction.Create(InventoryTransactionType.Receipt, _itemId, _warehouseId, quantity, stockStatus: StockStatus.Available);
        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(receipt, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, receipt, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private Task<decimal> BalanceAsync(StockStatus status) =>
        _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == _itemId && b.WarehouseId == _warehouseId && b.StockStatus == status)
            .SumAsync(b => b.QuantityOnHand);

    /// <summary>10 gloves at 20 with 10% off and VAT, plus a taxed 100 installation service.</summary>
    private IReadOnlyList<SalesInvoiceLineInput> Lines() =>
    [
        new(_itemId, null, 10m, 20m, InvoiceDiscountType.Percentage, 10m, null, _vatId, null),
        new(null, "Installation", 1m, 100m, null, 0m, null, _vatId, null),
    ];

    private async Task<Guid> ConfirmedOrderAsync(IReadOnlyList<SalesInvoiceLineInput>? lines = null, InvoiceDiscountType? headerType = null, decimal headerValue = 0m)
    {
        var created = await new CreateSalesOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateSalesOrderCommand(_customerId, Day, _warehouseId, "Clinic restock", lines ?? Lines(), DiscountType: headerType, DiscountValue: headerValue),
            CancellationToken.None);
        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);

        var submitted = await new SubmitSalesOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _user, _clock)
            .Handle(new SubmitSalesOrderCommand(created.Value), CancellationToken.None);
        Assert.True(submitted.IsSuccess, submitted.IsFailure ? submitted.FirstError.Message : null);

        var confirmed = await ConfirmHandler().Handle(new ConfirmSalesOrderCommand(created.Value), CancellationToken.None);
        Assert.True(confirmed.IsSuccess, confirmed.IsFailure ? confirmed.FirstError.Message : null);

        _fixture.DbContext.ChangeTracker.Clear();
        return created.Value;
    }

    private ConfirmSalesOrderCommandHandler ConfirmHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, _fixture.DocumentNumberGenerator, _user, _clock);

    private CreateDeliveryNoteCommandHandler DeliveryHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, _fixture.DocumentNumberGenerator, _user, _clock);

    private async Task<Guid> DeliverAsync(Guid orderId, decimal? quantity = null)
    {
        var order = await _fixture.DbContext.SalesOrders.AsNoTracking().Include(o => o.Lines).FirstAsync(o => o.Id == orderId);
        var goods = order.Lines.Single(l => l.ItemId is not null);

        var result = await DeliveryHandler().Handle(
            new CreateDeliveryNoteCommand(orderId, Day, Lines: quantity is { } q ? [new DeliveryNoteLineInput(goods.Id, q)] : null),
            CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    private Task<SalesOrder> OrderAsync(Guid id) =>
        _fixture.DbContext.SalesOrders.AsNoTracking().Include(o => o.Lines).FirstAsync(o => o.Id == id);

    private Task<SalesInvoice> InvoiceAsync(Guid id) =>
        _fixture.DbContext.SalesInvoices.AsNoTracking().Include(i => i.Lines).FirstAsync(i => i.Id == id);

    // ---- reservation --------------------------------------------------------------------------------

    [Fact]
    public async Task Confirm_ReservesTheGoods_MovingThemFromAvailableToReserved()
    {
        await StockOnHandAsync(25m);

        var orderId = await ConfirmedOrderAsync();

        var order = await OrderAsync(orderId);
        Assert.Equal(SalesOrderStatus.Reserved, order.Status);
        Assert.Equal(10m, order.Lines.Single(l => l.ItemId is not null).ReservedQuantity);
        Assert.Equal(15m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(10m, await BalanceAsync(StockStatus.Reserved));

        var reservation = await _fixture.DbContext.StockReservations.AsNoTracking().SingleAsync();
        Assert.Equal(ReservationType.SalesOrder, reservation.Type);
        Assert.Equal(ReservationStrength.Hard, reservation.Strength);
    }

    [Fact]
    public async Task Confirm_ShortOfStock_HoldsWhatThereIs_AndLaterReservationTopsItUp()
    {
        await StockOnHandAsync(4m);

        var orderId = await ConfirmedOrderAsync();

        var order = await OrderAsync(orderId);
        Assert.Equal(SalesOrderStatus.Confirmed, order.Status);
        Assert.Equal(4m, order.Lines.Single(l => l.ItemId is not null).ReservedQuantity);
        Assert.Equal(0m, await BalanceAsync(StockStatus.Available));

        await StockOnHandAsync(20m);
        var reserved = await new ReserveSalesOrderStockCommandHandler(
                _fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, _fixture.DocumentNumberGenerator, _user, _clock)
            .Handle(new ReserveSalesOrderStockCommand(orderId), CancellationToken.None);

        Assert.True(reserved.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(SalesOrderStatus.Reserved, (await OrderAsync(orderId)).Status);
        Assert.Equal(10m, await BalanceAsync(StockStatus.Reserved));
        Assert.Equal(14m, await BalanceAsync(StockStatus.Available));
    }

    [Fact]
    public async Task Cancel_ReleasesTheReservedStock()
    {
        await StockOnHandAsync(25m);
        var orderId = await ConfirmedOrderAsync();

        var result = await new CancelSalesOrderCommandHandler(
                _fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, _fixture.DocumentNumberGenerator, _user, _clock)
            .Handle(new CancelSalesOrderCommand(orderId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(SalesOrderStatus.Cancelled, (await OrderAsync(orderId)).Status);
        Assert.Equal(25m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(0m, await BalanceAsync(StockStatus.Reserved));
    }

    // ---- delivery -----------------------------------------------------------------------------------

    [Fact]
    public async Task PartialDelivery_IssuesFromTheReservation_AndLeavesTheRestHeld()
    {
        await StockOnHandAsync(25m);
        var orderId = await ConfirmedOrderAsync();

        var noteId = await DeliverAsync(orderId, 4m);

        var order = await OrderAsync(orderId);
        var goods = order.Lines.Single(l => l.ItemId is not null);
        Assert.Equal(SalesOrderStatus.PartiallyDelivered, order.Status);
        Assert.Equal(4m, goods.DeliveredQuantity);
        Assert.Equal(6m, goods.ReservedQuantity);
        Assert.Equal(6m, await BalanceAsync(StockStatus.Reserved));
        Assert.Equal(15m, await BalanceAsync(StockStatus.Available));

        var note = await _fixture.DbContext.DeliveryNotes.AsNoTracking().Include(n => n.Lines).FirstAsync(n => n.Id == noteId);
        var line = Assert.Single(note.Lines);
        Assert.Equal(10m, line.OrderedQuantity);
        Assert.Equal(4m, line.Quantity);

        var issue = await _fixture.DbContext.InventoryTransactions.AsNoTracking().SingleAsync(t => t.Type == InventoryTransactionType.Issue);
        Assert.Equal(note.Number, issue.ReferenceNumber);
        Assert.Equal(StockStatus.Reserved, issue.StockStatus);
    }

    [Fact]
    public async Task FullDelivery_ShipsEverythingOpen()
    {
        await StockOnHandAsync(25m);
        var orderId = await ConfirmedOrderAsync();

        await DeliverAsync(orderId);

        var order = await OrderAsync(orderId);
        Assert.Equal(SalesOrderStatus.Delivered, order.Status);
        Assert.Equal(15m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(0m, await BalanceAsync(StockStatus.Reserved));
    }

    /// <summary>Credit is checked again before goods leave: invoices raised since confirmation may have used the room.</summary>
    [Fact]
    public async Task Delivery_WhenTheCustomerIsNowOverTheirLimit_IsBlockedUnlessOverridden()
    {
        await StockOnHandAsync(25m);
        var orderId = await ConfirmedOrderAsync();

        var customer = await _fixture.DbContext.Customers.FirstAsync(c => c.Id == _customerId);
        customer.SetCreditTerms(100m, CreditLimitAction.Block);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var blocked = await DeliveryHandler().Handle(new CreateDeliveryNoteCommand(orderId, Day), CancellationToken.None);

        Assert.True(blocked.IsFailure);
        Assert.Equal("SalesOrder.CreditLimitExceeded", blocked.FirstError.Code);
        Assert.Equal(15m, await BalanceAsync(StockStatus.Available));
        _fixture.DbContext.ChangeTracker.Clear();

        _user.GrantedPermissions = ["billing:credit:override"];
        var overridden = await DeliveryHandler().Handle(new CreateDeliveryNoteCommand(orderId, Day, OverrideCreditLimit: true), CancellationToken.None);

        Assert.True(overridden.IsSuccess, overridden.IsFailure ? overridden.FirstError.Message : null);
    }

    [Fact]
    public async Task Delivery_BeyondReservedAndAvailableStock_FailsWithoutTouchingStock()
    {
        await StockOnHandAsync(3m);
        var orderId = await ConfirmedOrderAsync();

        var order = await OrderAsync(orderId);
        var result = await DeliveryHandler().Handle(
            new CreateDeliveryNoteCommand(orderId, Day, Lines: [new DeliveryNoteLineInput(order.Lines.Single(l => l.ItemId is not null).Id, 5m)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SalesOrder.InsufficientStock", result.FirstError.Code);
    }

    // ---- invoicing ----------------------------------------------------------------------------------

    [Fact]
    public async Task InvoiceFromDelivery_BillsExactlyWhatShipped_WithTheOrdersPricing()
    {
        await StockOnHandAsync(25m);
        var orderId = await ConfirmedOrderAsync();
        var noteId = await DeliverAsync(orderId, 4m);

        var result = await new CreateInvoiceFromDeliveryCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new CreateInvoiceFromDeliveryCommand(noteId, _fiscalPeriodId, Day), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var invoice = await InvoiceAsync(result.Value);
        var order = await OrderAsync(orderId);
        var orderLine = order.Lines.Single(l => l.ItemId is not null);
        var line = Assert.Single(invoice.Lines);

        Assert.Equal(orderId, invoice.SalesOrderId);
        Assert.Equal(noteId, invoice.DeliveryNoteId);
        Assert.Equal(orderLine.Id, line.SalesOrderLineId);
        Assert.Equal(4m, line.Quantity);
        Assert.Equal(20m, line.UnitPrice);
        Assert.Equal(72m, line.NetAmount);   // 4 x 20 less the order's 10%
        Assert.Equal(10.8m, line.TaxAmount); // the order's VAT on that share
        Assert.Equal(82.8m, invoice.Amount);
        Assert.Equal(SalesInvoiceStatus.Draft, invoice.Status);

        Assert.Equal(4m, orderLine.InvoicedQuantity);
        var note = await _fixture.DbContext.DeliveryNotes.AsNoTracking().FirstAsync(n => n.Id == noteId);
        Assert.Equal(DeliveryNoteStatus.Invoiced, note.Status);
        Assert.Equal(invoice.Id, note.SalesInvoiceId);
    }

    [Fact]
    public async Task InvoiceFromDelivery_Twice_IsRefused()
    {
        await StockOnHandAsync(25m);
        var orderId = await ConfirmedOrderAsync();
        var noteId = await DeliverAsync(orderId, 4m);
        var handler = new CreateInvoiceFromDeliveryCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        await handler.Handle(new CreateInvoiceFromDeliveryCommand(noteId, _fiscalPeriodId, Day), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var again = await handler.Handle(new CreateInvoiceFromDeliveryCommand(noteId, _fiscalPeriodId, Day), CancellationToken.None);

        Assert.True(again.IsFailure);
        Assert.Equal("DeliveryNote.AlreadyInvoiced", again.FirstError.Code);
    }

    [Fact]
    public async Task InvoiceFromDelivery_AFixedOrderDiscountIsSharedAcrossPartialInvoices_NotRepeated()
    {
        await StockOnHandAsync(25m);
        IReadOnlyList<SalesInvoiceLineInput> goodsOnly = [new(_itemId, null, 10m, 20m, null, 0m, null, null, null)];
        var orderId = await ConfirmedOrderAsync(goodsOnly, InvoiceDiscountType.FixedAmount, 50m);
        var handler = new CreateInvoiceFromDeliveryCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var first = await handler.Handle(new CreateInvoiceFromDeliveryCommand(await DeliverAsync(orderId, 4m), _fiscalPeriodId, Day), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        var second = await handler.Handle(new CreateInvoiceFromDeliveryCommand(await DeliverAsync(orderId, 6m), _fiscalPeriodId, Day), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(first.IsSuccess, first.IsFailure ? first.FirstError.Message : null);
        Assert.True(second.IsSuccess, second.IsFailure ? second.FirstError.Message : null);
        var invoices = new[] { await InvoiceAsync(first.Value), await InvoiceAsync(second.Value) };
        Assert.Equal(20m, invoices[0].DiscountTotal);
        Assert.Equal(30m, invoices[1].DiscountTotal);
        Assert.Equal((await OrderAsync(orderId)).Total, invoices.Sum(i => i.Amount));
        Assert.Equal(SalesOrderStatus.Invoiced, (await OrderAsync(orderId)).Status);
    }

    [Fact]
    public async Task InvoiceFromDelivery_WhenTodaysRulesPriceItDifferently_IsRefusedUnlessAccepted()
    {
        await StockOnHandAsync(25m);
        var orderId = await ConfirmedOrderAsync();
        var noteId = await DeliverAsync(orderId, 4m);

        // An automatic discount introduced after the order was agreed would silently cut the invoice.
        _fixture.DbContext.DiscountRuleSets.Add(TestInvoices.PercentOff("SPRING", 5m, DiscountStage.Invoice));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
        var handler = new CreateInvoiceFromDeliveryCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var refused = await handler.Handle(new CreateInvoiceFromDeliveryCommand(noteId, _fiscalPeriodId, Day), CancellationToken.None);

        Assert.True(refused.IsFailure);
        Assert.Equal("SalesInvoice.PricingChanged", refused.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        var accepted = await handler.Handle(new CreateInvoiceFromDeliveryCommand(noteId, _fiscalPeriodId, Day, AcceptPricingChanges: true), CancellationToken.None);

        Assert.True(accepted.IsSuccess, accepted.IsFailure ? accepted.FirstError.Message : null);
    }

    [Fact]
    public async Task DirectInvoice_BillsTheServices_AndNotTheGoods()
    {
        await StockOnHandAsync(25m);
        var orderId = await ConfirmedOrderAsync();

        var result = await new CreateDirectInvoiceFromSalesOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new CreateDirectInvoiceFromSalesOrderCommand(orderId, _fiscalPeriodId, Day), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        var invoice = await InvoiceAsync(result.Value);
        var line = Assert.Single(invoice.Lines);
        Assert.Null(line.ItemId);
        Assert.Equal(115m, invoice.Amount);
        Assert.Equal(1m, (await OrderAsync(orderId)).Lines.Single(l => l.ItemId is null).InvoicedQuantity);

        var again = await new CreateDirectInvoiceFromSalesOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new CreateDirectInvoiceFromSalesOrderCommand(orderId, _fiscalPeriodId, Day), CancellationToken.None);
        Assert.Equal("SalesOrder.NothingToInvoiceDirectly", again.FirstError.Code);
    }

    [Fact]
    public async Task CancellingTheInvoice_HandsTheQuantitiesBackToTheOrderAndDelivery()
    {
        await StockOnHandAsync(25m);
        var orderId = await ConfirmedOrderAsync();
        var noteId = await DeliverAsync(orderId);
        var invoiced = await new CreateInvoiceFromDeliveryCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new CreateInvoiceFromDeliveryCommand(noteId, _fiscalPeriodId, Day), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var cancelled = await new CancelSalesInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new CancelSalesInvoiceCommand(invoiced.Value), CancellationToken.None);

        Assert.True(cancelled.IsSuccess, cancelled.IsFailure ? cancelled.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        var goods = (await OrderAsync(orderId)).Lines.Single(l => l.ItemId is not null);
        Assert.Equal(0m, goods.InvoicedQuantity);
        Assert.Equal(10m, goods.InvoiceableQuantity);
        var note = await _fixture.DbContext.DeliveryNotes.AsNoTracking().FirstAsync(n => n.Id == noteId);
        Assert.Equal(DeliveryNoteStatus.Delivered, note.Status);
        Assert.Null(note.SalesInvoiceId);
    }

    // ---- company ---------------------------------------------------------------------------------------

    /// <summary>An order takes the company that owns its warehouse, and the invoice raised from it books there too.</summary>
    [Fact]
    public async Task AnOrder_TakesItsWarehousesCompany_AndItsInvoiceBooksThere()
    {
        var company = Company.Create("LAB", "GreenLand Labs");
        _fixture.DbContext.Companies.Add(company);
        _fixture.DbContext.WarehouseCompanies.Add(WarehouseCompany.Create(_warehouseId, company.Id));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await StockOnHandAsync(25m);
        var orderId = await ConfirmedOrderAsync();
        Assert.Equal(company.Id, (await OrderAsync(orderId)).CompanyId);

        var noteId = await DeliverAsync(orderId);
        var invoiced = await new CreateInvoiceFromDeliveryCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new CreateInvoiceFromDeliveryCommand(noteId, _fiscalPeriodId, Day), CancellationToken.None);
        Assert.True(invoiced.IsSuccess, invoiced.IsFailure ? invoiced.FirstError.Message : null);
        Assert.Equal(company.Id, (await InvoiceAsync(invoiced.Value)).CompanyId);
    }

    [Fact]
    public async Task AnOrderForOneCompany_ShippingFromAnothersWarehouse_IsRefused()
    {
        var lab = Company.Create("LAB", "GreenLand Labs");
        var hospital = Company.Create("HOSP", "GreenLand Hospital");
        _fixture.DbContext.Companies.AddRange(lab, hospital);
        _fixture.DbContext.WarehouseCompanies.Add(WarehouseCompany.Create(_warehouseId, lab.Id));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var created = await new CreateSalesOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateSalesOrderCommand(_customerId, Day, _warehouseId, null, Lines(), CompanyId: hospital.Id), CancellationToken.None);

        Assert.Equal("SalesOrder.WarehouseOfAnotherCompany", created.FirstError.Code);
    }

    // ---- voids and returns ---------------------------------------------------------------------------

    /// <summary>Receives stock at a known cost, so deliveries and returns carry it.</summary>
    private async Task CostedStockOnHandAsync(decimal quantity, decimal unitCost)
    {
        _fixture.DbContext.Currencies.Add(Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true));
        var receipt = InventoryTransaction.Create(InventoryTransactionType.Receipt, _itemId, _warehouseId, quantity, stockStatus: StockStatus.Available);
        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(receipt, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, receipt, CancellationToken.None);
        await InventoryCostProjector.AbsorbAsync(_fixture.DbContext, receipt, unitCost, "USD", CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>All 10 gloves delivered, invoiced (180 net + 27 VAT) and posted.</summary>
    private async Task<(Guid NoteId, Guid InvoiceId)> InvoicedDeliveryAsync()
    {
        await CostedStockOnHandAsync(25m, 8m);
        var orderId = await ConfirmedOrderAsync();
        var noteId = await DeliverAsync(orderId);

        var invoiced = await new CreateInvoiceFromDeliveryCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new CreateInvoiceFromDeliveryCommand(noteId, _fiscalPeriodId, Day), CancellationToken.None);
        Assert.True(invoiced.IsSuccess, invoiced.IsFailure ? invoiced.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var posted = await new PostSalesInvoiceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _clock, _user)
            .Handle(new PostSalesInvoiceCommand(invoiced.Value), CancellationToken.None);
        Assert.True(posted.IsSuccess, posted.IsFailure ? posted.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        return (noteId, invoiced.Value);
    }

    private CreateSalesReturnCommandHandler ReturnHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, _clock);

    private async Task<Guid> NoteLineIdAsync(Guid noteId) =>
        (await _fixture.DbContext.DeliveryNotes.AsNoTracking().Include(n => n.Lines).FirstAsync(n => n.Id == noteId)).Lines.Single().Id;

    [Fact]
    public async Task VoidDelivery_PutsTheGoodsBackOnTheShelf_AndTheOrderCanDeliverThemAgain()
    {
        await CostedStockOnHandAsync(25m, 8m);
        var orderId = await ConfirmedOrderAsync();
        var noteId = await DeliverAsync(orderId, 4m);

        var result = await new VoidDeliveryNoteCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock)
            .Handle(new VoidDeliveryNoteCommand(noteId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var note = await _fixture.DbContext.DeliveryNotes.AsNoTracking().FirstAsync(n => n.Id == noteId);
        Assert.Equal(DeliveryNoteStatus.Voided, note.Status);
        var goods = (await OrderAsync(orderId)).Lines.Single(l => l.ItemId is not null);
        Assert.Equal(0m, goods.DeliveredQuantity);
        Assert.Equal(19m, await BalanceAsync(StockStatus.Available)); // 15 left unreserved + the 4 back
        Assert.Equal(6m, await BalanceAsync(StockStatus.Reserved));

        var back = await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .SingleAsync(t => t.Type == InventoryTransactionType.ReturnIn && t.ReasonCode == InventoryReasonCodes.SalesDeliveryVoid);
        Assert.Equal(8m, back.UnitCost);

        var again = await DeliveryHandler().Handle(new CreateDeliveryNoteCommand(orderId, Day), CancellationToken.None);
        Assert.True(again.IsSuccess, again.IsFailure ? again.FirstError.Message : null);
    }

    [Fact]
    public async Task VoidDelivery_OnceInvoiced_IsRefused()
    {
        var (noteId, _) = await InvoicedDeliveryAsync();

        var result = await new VoidDeliveryNoteCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock)
            .Handle(new VoidDeliveryNoteCommand(noteId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("DeliveryNote.CannotVoid", result.FirstError.Code);
    }

    [Fact]
    public async Task SalesReturn_RestocksAtTheDeliveredCost_AndCreditsJustTheReturnedShareOfThatLine()
    {
        var (noteId, invoiceId) = await InvoicedDeliveryAsync();
        var lineId = await NoteLineIdAsync(noteId);

        var result = await ReturnHandler().Handle(
            new CreateSalesReturnCommand(noteId, Day, _fiscalPeriodId, [new SalesReturnLineInput(lineId, 4m)], "Damaged box"),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var salesReturn = await _fixture.DbContext.SalesReturns.AsNoTracking().Include(r => r.Lines).FirstAsync(r => r.Id == result.Value);
        Assert.Equal(82.8m, salesReturn.CreditAmount); // 4 of 10: 72 net + 10.8 VAT
        Assert.Equal(8m, Assert.Single(salesReturn.Lines).UnitCost);

        var invoice = await InvoiceAsync(invoiceId);
        Assert.Equal(207m - 82.8m, invoice.Balance);

        var credit = await _fixture.DbContext.CustomerCreditNotes.AsNoTracking().FirstAsync(c => c.Id == salesReturn.CustomerCreditNoteId);
        Assert.Equal(82.8m, credit.Amount);

        var reversal = await _fixture.DbContext.TaxTransactions.AsNoTracking().SingleAsync(t => t.ReversesTaxTransactionId != null);
        Assert.Equal(-10.8m, reversal.TaxAmount);

        var note = await _fixture.DbContext.DeliveryNotes.AsNoTracking().Include(n => n.Lines).FirstAsync(n => n.Id == noteId);
        Assert.Equal(4m, note.Lines.Single().ReturnedQuantity);
        Assert.Equal(19m, await BalanceAsync(StockStatus.Available)); // 15 never ordered + 4 back
    }

    [Fact]
    public async Task SalesReturn_MoreThanIsLeftToReturn_IsRefused()
    {
        var (noteId, _) = await InvoicedDeliveryAsync();
        var lineId = await NoteLineIdAsync(noteId);

        var first = await ReturnHandler().Handle(
            new CreateSalesReturnCommand(noteId, Day, _fiscalPeriodId, [new SalesReturnLineInput(lineId, 6m)]), CancellationToken.None);
        Assert.True(first.IsSuccess, first.IsFailure ? first.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await ReturnHandler().Handle(
            new CreateSalesReturnCommand(noteId, Day, _fiscalPeriodId, [new SalesReturnLineInput(lineId, 5m)]), CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal(15m + 6m, await BalanceAsync(StockStatus.Available));
    }

    [Fact]
    public async Task SalesReturn_OnADeliveryNotYetInvoiced_IsRefused()
    {
        await CostedStockOnHandAsync(25m, 8m);
        var orderId = await ConfirmedOrderAsync();
        var noteId = await DeliverAsync(orderId);
        var lineId = await NoteLineIdAsync(noteId);

        var result = await ReturnHandler().Handle(
            new CreateSalesReturnCommand(noteId, Day, _fiscalPeriodId, [new SalesReturnLineInput(lineId, 1m)]), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SalesReturn.NotInvoiced", result.FirstError.Code);
    }

    // ---- quotation ----------------------------------------------------------------------------------

    [Fact]
    public async Task AcceptedQuotation_BecomesAnOrderWithTheSameLinesAndFigures()
    {
        var created = await new CreateQuotationCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateQuotationCommand(_customerId, Day, Day.AddDays(14), "Annual supply", Lines()), CancellationToken.None);
        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);

        var status = new ChangeQuotationStatusCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock);
        Assert.True((await status.Handle(new ChangeQuotationStatusCommand(created.Value, QuotationAction.Send), CancellationToken.None)).IsSuccess);
        Assert.True((await status.Handle(new ChangeQuotationStatusCommand(created.Value, QuotationAction.Accept), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var converted = await new ConvertQuotationToSalesOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new ConvertQuotationToSalesOrderCommand(created.Value, Day.AddDays(1), _warehouseId), CancellationToken.None);

        Assert.True(converted.IsSuccess, converted.IsFailure ? converted.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        var quotation = await _fixture.DbContext.Quotations.AsNoTracking().Include(q => q.Lines).FirstAsync(q => q.Id == created.Value);
        var order = await OrderAsync(converted.Value);
        Assert.Equal(QuotationStatus.Converted, quotation.Status);
        Assert.Equal(order.Id, quotation.SalesOrderId);
        Assert.Equal(quotation.Id, order.SourceQuotationId);
        Assert.Equal(quotation.Total, order.Total);
        Assert.Equal(quotation.Lines.Select(l => (l.ItemId, l.Quantity, l.NetAmount, l.TaxAmount)),
            order.Lines.OrderBy(l => l.LineNumber).Select(l => (l.ItemId, l.Quantity, l.NetAmount, l.TaxAmount)));
    }

    [Fact]
    public async Task ReviseQuotation_WithoutNewLines_ReoffersTheSameLinesAsTheNextRevision()
    {
        var created = await new CreateQuotationCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateQuotationCommand(_customerId, Day, Day.AddDays(14), null, Lines()), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var revised = await new ReviseQuotationCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new ReviseQuotationCommand(created.Value, Day.AddDays(1), Day.AddDays(30)), CancellationToken.None);

        Assert.True(revised.IsSuccess, revised.IsFailure ? revised.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        var all = await _fixture.DbContext.Quotations.AsNoTracking().Include(q => q.Lines).OrderBy(q => q.Revision).ToListAsync();
        Assert.Equal([QuotationStatus.Superseded, QuotationStatus.Draft], all.Select(q => q.Status));
        Assert.Equal(all[0].Number, all[1].Number);
        Assert.Equal(all[0].Total, all[1].Total);
        Assert.Equal(2, all[1].Lines.Count);
    }
}
