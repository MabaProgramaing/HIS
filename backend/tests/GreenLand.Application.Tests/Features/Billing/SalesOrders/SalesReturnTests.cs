using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;
using GreenLand.Application.Features.Billing.SalesOrders;
using GreenLand.Application.Features.Billing.SalesReturns;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.SalesOrders;

/// <summary>Sales returns (spec §184, §186) and delivery-note voiding against a real SQLite database: revenue,
/// tax and the receivable are reversed in proportion, and stock comes back at the cost it shipped at.</summary>
public class SalesReturnTests : IDisposable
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
    private readonly Guid _receivableId;
    private readonly Guid _revenueId;
    private readonly Guid _vatPayableId;

    public SalesReturnTests()
    {
        var db = _fixture.DbContext;

        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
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

        db.Currencies.Add(currency);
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
        _receivableId = receivable.Id;
        _revenueId = revenue.Id;
        _vatPayableId = vatPayable.Id;

        db.ChangeTracker.Clear();
    }

    public void Dispose() => _fixture.Dispose();

    /// <summary>Gloves received at a cost of 5 each.</summary>
    private async Task StockOnHandAsync(decimal quantity)
    {
        var receipt = InventoryTransaction.Create(InventoryTransactionType.Receipt, _itemId, _warehouseId, quantity, stockStatus: StockStatus.Available);
        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(receipt, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, receipt, CancellationToken.None);
        await InventoryCostProjector.ReceiveAsync(_fixture.DbContext, receipt, 5m, "USD", CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private Task<decimal> BalanceAsync(StockStatus status) =>
        _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == _itemId && b.WarehouseId == _warehouseId && b.StockStatus == status)
            .SumAsync(b => b.QuantityOnHand);

    private CreateDeliveryNoteCommandHandler DeliveryHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, _fixture.DocumentNumberGenerator, _user, _clock);

    private CreateSalesReturnCommandHandler ReturnHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, _fixture.DocumentNumberGenerator, _user, _clock);

    private VoidDeliveryNoteCommandHandler VoidHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, _fixture.DocumentNumberGenerator, _user, _clock);

    /// <summary>10 gloves at 20 with VAT, confirmed (and so reserved).</summary>
    private async Task<Guid> ConfirmedOrderAsync()
    {
        var created = await new CreateSalesOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateSalesOrderCommand(_customerId, Day, _warehouseId, "Clinic restock", [new SalesInvoiceLineInput(_itemId, null, 10m, 20m, null, 0m, null, _vatId, null)]),
            CancellationToken.None);
        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);

        Assert.True((await new SubmitSalesOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _user, _clock)
            .Handle(new SubmitSalesOrderCommand(created.Value), CancellationToken.None)).IsSuccess);

        var confirmed = await new ConfirmSalesOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, _fixture.DocumentNumberGenerator, _user, _clock)
            .Handle(new ConfirmSalesOrderCommand(created.Value), CancellationToken.None);
        Assert.True(confirmed.IsSuccess, confirmed.IsFailure ? confirmed.FirstError.Message : null);

        _fixture.DbContext.ChangeTracker.Clear();
        return created.Value;
    }

    private async Task<Guid> DeliverAsync(Guid orderId, decimal quantity)
    {
        var order = await _fixture.DbContext.SalesOrders.AsNoTracking().Include(o => o.Lines).FirstAsync(o => o.Id == orderId);
        var result = await DeliveryHandler().Handle(
            new CreateDeliveryNoteCommand(orderId, Day, Lines: [new DeliveryNoteLineInput(order.Lines.Single().Id, quantity)]), CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    /// <summary>Delivers 8 of the 10 and posts the invoice for them: 160 net + 24 VAT.</summary>
    private async Task<(Guid NoteId, SalesInvoice Invoice)> DeliveredAndInvoicedAsync()
    {
        await StockOnHandAsync(25m);
        var orderId = await ConfirmedOrderAsync();
        var noteId = await DeliverAsync(orderId, 8m);

        var drafted = await new CreateInvoiceFromDeliveryCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new CreateInvoiceFromDeliveryCommand(noteId, _fiscalPeriodId, Day), CancellationToken.None);
        Assert.True(drafted.IsSuccess, drafted.IsFailure ? drafted.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var posted = await new PostSalesInvoiceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _clock, _user)
            .Handle(new PostSalesInvoiceCommand(drafted.Value), CancellationToken.None);
        Assert.True(posted.IsSuccess, posted.IsFailure ? posted.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var invoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().Include(i => i.Lines).FirstAsync(i => i.Id == drafted.Value);
        return (noteId, invoice);
    }

    [Fact]
    public async Task PartialReturn_ReversesRevenueTaxAndReceivable_AndRestocksAtTheShippedCost()
    {
        var (_, invoice) = await DeliveredAndInvoicedAsync();
        Assert.Equal(184m, invoice.Amount);
        var availableBefore = await BalanceAsync(StockStatus.Available);

        var result = await ReturnHandler().Handle(
            new CreateSalesReturnCommand(invoice.Id, _fiscalPeriodId, Day, [new SalesReturnLineInput(invoice.Lines.Single().Id, 3m)], "Damaged box"),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var salesReturn = await _fixture.DbContext.SalesReturns.AsNoTracking().Include(r => r.Lines).SingleAsync();
        Assert.Equal(60m, salesReturn.NetAmount);
        Assert.Equal(9m, salesReturn.TaxAmount);
        Assert.True(salesReturn.Lines.Single().Restocked);

        var entry = await _fixture.DbContext.JournalEntries.AsNoTracking().Include(e => e.Lines).SingleAsync(e => e.Id == salesReturn.JournalEntryId);
        Assert.Equal(60m, entry.Lines.Single(l => l.AccountId == _revenueId).DebitAmount);
        Assert.Equal(9m, entry.Lines.Single(l => l.AccountId == _vatPayableId).DebitAmount);
        Assert.Equal(69m, entry.Lines.Single(l => l.AccountId == _receivableId).CreditAmount);

        var updated = await _fixture.DbContext.SalesInvoices.AsNoTracking().FirstAsync(i => i.Id == invoice.Id);
        Assert.Equal(115m, updated.Balance);

        var taxReversal = await _fixture.DbContext.TaxTransactions.AsNoTracking().SingleAsync(t => t.ReversesTaxTransactionId != null);
        Assert.Equal(-9m, taxReversal.TaxAmount);

        Assert.Equal(availableBefore + 3m, await BalanceAsync(StockStatus.Available));
        var restock = await _fixture.DbContext.InventoryTransactions.AsNoTracking().SingleAsync(t => t.Type == InventoryTransactionType.ReturnIn);
        Assert.Equal(InventoryReasonCodes.SalesReturn, restock.ReasonCode);
        Assert.Equal(5m, restock.UnitCost);
    }

    [Fact]
    public async Task Returns_CannotExceedWhatWasSold_AndTheLastOneTakesBackExactlyTheRest()
    {
        var (_, invoice) = await DeliveredAndInvoicedAsync();
        var lineId = invoice.Lines.Single().Id;

        Assert.True((await ReturnHandler().Handle(
            new CreateSalesReturnCommand(invoice.Id, _fiscalPeriodId, Day, [new SalesReturnLineInput(lineId, 3m)]), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var tooMany = await ReturnHandler().Handle(
            new CreateSalesReturnCommand(invoice.Id, _fiscalPeriodId, Day, [new SalesReturnLineInput(lineId, 6m)]), CancellationToken.None);
        Assert.True(tooMany.IsFailure);
        Assert.Equal("SalesReturn.Invalid", tooMany.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True((await ReturnHandler().Handle(
            new CreateSalesReturnCommand(invoice.Id, _fiscalPeriodId, Day, [new SalesReturnLineInput(lineId, 5m)]), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var returns = await _fixture.DbContext.SalesReturns.AsNoTracking().ToListAsync();
        Assert.Equal(184m, returns.Sum(r => r.NetAmount + r.TaxAmount));

        var updated = await _fixture.DbContext.SalesInvoices.AsNoTracking().FirstAsync(i => i.Id == invoice.Id);
        Assert.Equal(0m, updated.Balance);
    }

    [Fact]
    public async Task VoidingAnUninvoicedDelivery_PutsTheStockBack_AndReopensAndReReservesTheOrder()
    {
        await StockOnHandAsync(25m);
        var orderId = await ConfirmedOrderAsync();
        var noteId = await DeliverAsync(orderId, 4m);
        Assert.Equal(15m, await BalanceAsync(StockStatus.Available));

        var result = await VoidHandler().Handle(new VoidDeliveryNoteCommand(noteId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var note = await _fixture.DbContext.DeliveryNotes.AsNoTracking().FirstAsync(n => n.Id == noteId);
        Assert.Equal(DeliveryNoteStatus.Voided, note.Status);

        var order = await _fixture.DbContext.SalesOrders.AsNoTracking().Include(o => o.Lines).FirstAsync(o => o.Id == orderId);
        Assert.Equal(SalesOrderStatus.Reserved, order.Status);
        Assert.Equal(0m, order.Lines.Single().DeliveredQuantity);
        Assert.Equal(10m, order.Lines.Single().ReservedQuantity);
        Assert.Equal(10m, await BalanceAsync(StockStatus.Reserved));
        Assert.Equal(15m, await BalanceAsync(StockStatus.Available));
    }

    [Fact]
    public async Task VoidingAnInvoicedDelivery_IsRefused()
    {
        var (noteId, _) = await DeliveredAndInvoicedAsync();

        var result = await VoidHandler().Handle(new VoidDeliveryNoteCommand(noteId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("DeliveryNote.CannotVoid", result.FirstError.Code);
    }
}
