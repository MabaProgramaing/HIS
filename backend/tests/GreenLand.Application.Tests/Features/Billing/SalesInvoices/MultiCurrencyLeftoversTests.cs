using GreenLand.Application.Features.Billing.BankAccounts.Commands.CreateBankAccount;
using GreenLand.Application.Features.Billing.BankTransactions.Commands.RecordBankDeposit;
using GreenLand.Application.Features.Billing.BankTransactions.Commands.RecordBankTransfer;
using GreenLand.Application.Features.Billing.Credit;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.ApplyCustomerCredit;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerAdvance;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RefundCustomerCredit;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CreatePurchaseInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;
using GreenLand.Application.Features.Billing.SalesOrders;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.SalesInvoices;

/// <summary>The rest of spec §44-46: buying/selling rates, fixed discounts in the document's currency, quotations and orders
/// in a currency, advances held in a currency, and bank accounts in a currency.</summary>
public class MultiCurrencyLeftoversTests : IDisposable
{
    private static readonly DateOnly Date = new(2026, 1, 20);
    private static readonly DateOnly Later = new(2026, 1, 28);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _user = new() { UserId = Guid.NewGuid() };
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Guid _periodId;
    private readonly Guid _receivableId;
    private readonly Guid _revenueId;
    private readonly Guid _payableId;
    private readonly Guid _expenseId;
    private readonly Guid _cashId;
    private readonly Guid _advancesId;
    private readonly Guid _gainId;
    private readonly Guid _lossId;
    private readonly Guid _customerId;
    private readonly Guid _supplierId;

    public MultiCurrencyLeftoversTests()
    {
        // JOD base; one US dollar is 0.709 JOD (average) until the 25th, 0.72 after.
        var db = _fixture.DbContext;
        var customer = Customer.Create("CUST1", "Acme Corp", null, 0m, 30);
        customer.SetCurrency("USD");
        var supplier = Supplier.Create("SUP1", "Acme Supplies", null, 30);
        supplier.SetCurrency("USD");
        var year = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(year.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Operating Expense", AccountType.Expense, isPostingAccount: true);
        var cash = Account.Create("1000", "Bank", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var advances = Account.Create("2200", "Customer Advances", AccountType.Liability, isPostingAccount: true);
        var gain = Account.Create("4900", "Exchange Gain", AccountType.Revenue, isPostingAccount: true);
        var loss = Account.Create("5900", "Exchange Loss", AccountType.Expense, isPostingAccount: true);

        db.Currencies.AddRange(Currency.Create("JOD", "Jordanian Dinar", "JD", 3, isBaseCurrency: true), Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: false));
        db.ExchangeRates.AddRange(
            ExchangeRate.Create("USD", 0.709m, new DateOnly(2026, 1, 1), ExchangeRateSource.Manual),
            ExchangeRate.Create("USD", 0.72m, new DateOnly(2026, 1, 25), ExchangeRateSource.Manual));
        db.Customers.Add(customer);
        db.BillingSuppliers.Add(supplier);
        db.FiscalYears.Add(year);
        db.FiscalPeriods.Add(period);
        db.Accounts.AddRange(receivable, revenue, payable, expense, cash, advances, gain, loss);
        db.PostingRules.Add(PostingRule.Create(PostingRuleEvents.ExchangeDifferenceRealized, loss.Id, gain.Id, null));
        db.SaveChanges();
        db.ChangeTracker.Clear();

        (_periodId, _receivableId, _revenueId, _payableId, _expenseId) = (period.Id, receivable.Id, revenue.Id, payable.Id, expense.Id);
        (_cashId, _advancesId, _gainId, _lossId, _customerId, _supplierId) = (cash.Id, advances.Id, gain.Id, loss.Id, customer.Id, supplier.Id);
    }

    public void Dispose() => _fixture.Dispose();

    private async Task<Guid> SalesInvoiceAsync(decimal amount, bool post = false)
    {
        var created = await new CreateSalesInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateSalesInvoiceCommand(_customerId, _periodId, Date, _receivableId, _revenueId, null, null,
                [new SalesInvoiceLineInput(null, "Consultation", 1m, amount, null, 0m, null, null, null)]),
            CancellationToken.None);
        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        if (post)
        {
            var posted = await new PostSalesInvoiceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _clock, _user)
                .Handle(new PostSalesInvoiceCommand(created.Value), CancellationToken.None);
            Assert.True(posted.IsSuccess, posted.IsFailure ? posted.FirstError.Message : null);
            _fixture.DbContext.ChangeTracker.Clear();
        }

        return created.Value;
    }

    private Task<List<JournalEntryLine>> LinesAsync(Guid entryId) =>
        _fixture.DbContext.JournalEntryLines.AsNoTracking().Where(l => l.JournalEntryId == entryId).ToListAsync();

    // ---- rate types ----------------------------------------------------------------------------------

    [Fact]
    public async Task Receivables_UseTheBuyingRate_AndPayablesTheSellingRate_FallingBackToTheAverage()
    {
        _fixture.DbContext.ExchangeRates.Add(ExchangeRate.Create("USD", 0.705m, new DateOnly(2026, 1, 1), ExchangeRateSource.Manual, ExchangeRateType.Buying));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var invoiceId = await SalesInvoiceAsync(100m);
        Assert.Equal(0.705m, (await _fixture.DbContext.SalesInvoices.AsNoTracking().SingleAsync(i => i.Id == invoiceId)).ExchangeRate);

        // No selling rate is recorded, so the purchase invoice takes the average.
        var bill = await new CreatePurchaseInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreatePurchaseInvoiceCommand(_supplierId, _periodId, Date, _payableId, _expenseId, null, null, [TestInvoices.PurchaseLine(100m)]),
            CancellationToken.None);
        Assert.True(bill.IsSuccess, bill.IsFailure ? bill.FirstError.Message : null);
        Assert.Equal(0.709m, (await _fixture.DbContext.PurchaseInvoices.AsNoTracking().SingleAsync(i => i.Id == bill.Value)).ExchangeRate);
    }

    // ---- fixed discounts -------------------------------------------------------------------------------

    /// <summary>A fixed 7.09 JOD discount is 10 USD on a dollar invoice at 0.709, not 7.09 dollars.</summary>
    [Fact]
    public async Task AFixedDiscountConfiguredInTheBaseCurrency_IsConvertedToTheInvoicesCurrency()
    {
        var ruleSet = DiscountRuleSet.Create("FIX", "Fixed off", null, DiscountKind.Wholesale, DiscountDirection.Sales, DiscountApplication.Automatic, new DateOnly(2026, 1, 1));
        ruleSet.AddRule(DiscountStage.Invoice, InvoiceDiscountType.FixedAmount, 7.09m);
        _fixture.DbContext.DiscountRuleSets.Add(ruleSet);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var invoiceId = await SalesInvoiceAsync(1000m);

        var invoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().SingleAsync(i => i.Id == invoiceId);
        Assert.Equal("USD", invoice.CurrencyCode);
        Assert.Equal(10m, invoice.DiscountTotal);
        Assert.Equal(990m, invoice.Amount);
    }

    // ---- orders ----------------------------------------------------------------------------------------

    [Fact]
    public async Task AnOrderForAForeignCustomer_IsPricedInTheirCurrency_AndCountsTowardsCreditInTheBaseCurrency()
    {
        var created = await new CreateSalesOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateSalesOrderCommand(_customerId, Date, null, null, [new SalesInvoiceLineInput(null, "Installation", 1m, 1000m, null, 0m, _revenueId, null, null)]),
            CancellationToken.None);
        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);
        Assert.True((await new SubmitSalesOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _user, _clock)
            .Handle(new SubmitSalesOrderCommand(created.Value), CancellationToken.None)).IsSuccess);
        var confirmed = await new ConfirmSalesOrderCommandHandler(
                _fixture.UnitOfWork, _fixture.DbContext, _fixture.ConcurrencyLock, _fixture.DocumentNumberGenerator, _user, _clock)
            .Handle(new ConfirmSalesOrderCommand(created.Value), CancellationToken.None);
        Assert.True(confirmed.IsSuccess, confirmed.IsFailure ? confirmed.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var order = await _fixture.DbContext.SalesOrders.AsNoTracking().SingleAsync(o => o.Id == created.Value);
        Assert.Equal("USD", order.CurrencyCode);
        Assert.Equal(0.709m, order.ExchangeRate);

        var exposure = await new CreditControl(_fixture.DbContext, _user, _clock).ExposureAsync(_customerId, CancellationToken.None);
        Assert.Equal(709m, exposure!.OpenOrders);
    }

    // ---- advances --------------------------------------------------------------------------------------

    [Fact]
    public async Task AnAdvanceInDollars_SettlesADollarInvoice_AndIsRefundedWithTheExchangeDifferenceBooked()
    {
        var advance = await new RecordCustomerAdvanceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _clock).Handle(
            new RecordCustomerAdvanceCommand(_customerId, _periodId, Date, _cashId, _advancesId, 200m, null, CurrencyCode: "USD", ExchangeRate: 0.70m),
            CancellationToken.None);
        Assert.True(advance.IsSuccess, advance.IsFailure ? advance.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var payment = await _fixture.DbContext.CustomerPayments.AsNoTracking().SingleAsync(p => p.Id == advance.Value);
        Assert.Equal("USD", payment.CurrencyCode);
        Assert.Equal(140m, (await LinesAsync(payment.JournalEntryId)).Single(l => l.AccountId == _advancesId).BaseCurrencyCreditAmount);

        // Applied to an invoice booked at 0.709: the advance leaves at 0.70 (70.0) and the receivable clears at 70.9 -- a 0.9 loss.
        var invoiceId = await SalesInvoiceAsync(500m, post: true);
        var applied = await new ApplyCustomerCreditCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _clock).Handle(
            new ApplyCustomerCreditCommand(advance.Value, invoiceId, 100m, _periodId, Later, null), CancellationToken.None);
        Assert.True(applied.IsSuccess, applied.IsFailure ? applied.FirstError.Message : null);

        var applyLines = await LinesAsync(applied.Value);
        Assert.Equal(70.9m, applyLines.Single(l => l.AccountId == _receivableId).BaseCurrencyCreditAmount);
        Assert.Equal(0.9m, applyLines.Single(l => l.AccountId == _lossId).BaseCurrencyDebitAmount);
        Assert.Equal(400m, (await _fixture.DbContext.SalesInvoices.AsNoTracking().SingleAsync(i => i.Id == invoiceId)).Balance);
        _fixture.DbContext.ChangeTracker.Clear();

        // The rest goes back on the 28th at 0.72: 72 JOD of cash for 70 JOD of advance -- a 2 JOD loss.
        var refunded = await new RefundCustomerCreditCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _clock).Handle(
            new RefundCustomerCreditCommand(advance.Value, 100m, _cashId, _periodId, Later, null), CancellationToken.None);
        Assert.True(refunded.IsSuccess, refunded.IsFailure ? refunded.FirstError.Message : null);

        var refundLines = await LinesAsync(refunded.Value);
        Assert.Equal(72m, refundLines.Single(l => l.AccountId == _cashId).BaseCurrencyCreditAmount);
        Assert.Equal(2m, refundLines.Single(l => l.AccountId == _lossId).BaseCurrencyDebitAmount);
    }

    [Fact]
    public async Task AnAdvanceInOneCurrency_CannotSettleAnInvoiceInAnother()
    {
        var advance = await new RecordCustomerAdvanceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _clock).Handle(
            new RecordCustomerAdvanceCommand(_customerId, _periodId, Date, _cashId, _advancesId, 200m, null), CancellationToken.None);
        Assert.True(advance.IsSuccess, advance.IsFailure ? advance.FirstError.Message : null);
        var invoiceId = await SalesInvoiceAsync(500m, post: true);

        var applied = await new ApplyCustomerCreditCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _clock).Handle(
            new ApplyCustomerCreditCommand(advance.Value, invoiceId, 100m, _periodId, Later, null), CancellationToken.None);

        Assert.Equal("CustomerCredit.CurrencyMismatch", applied.FirstError.Code);
    }

    // ---- bank accounts ---------------------------------------------------------------------------------

    [Fact]
    public async Task ADollarBankAccount_TakesDepositsInDollars_AndATransferToADinarAccountIsValuedAtWhatArrived()
    {
        var usdGl = Account.Create("1020", "Bank USD", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        _fixture.DbContext.Accounts.Add(usdGl);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var create = new CreateBankAccountCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var usdBank = await create.Handle(new CreateBankAccountCommand("USD1", "Dollar account", "Arab Bank", "111", usdGl.Id, null, null, CurrencyCode: "USD"), CancellationToken.None);
        var jodBank = await create.Handle(new CreateBankAccountCommand("JOD1", "Dinar account", "Arab Bank", "222", _cashId, null, null), CancellationToken.None);
        Assert.True(usdBank.IsSuccess && jodBank.IsSuccess);

        var deposit = await new RecordBankDepositCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _clock).Handle(
            new RecordBankDepositCommand(usdBank.Value, _periodId, Date, 100m, _revenueId, null, null), CancellationToken.None);
        Assert.True(deposit.IsSuccess, deposit.IsFailure ? deposit.FirstError.Message : null);
        var depositTx = await _fixture.DbContext.BankTransactions.AsNoTracking().SingleAsync(t => t.Id == deposit.Value);
        var depositLine = (await LinesAsync(depositTx.JournalEntryId)).Single(l => l.AccountId == usdGl.Id);
        Assert.Equal(("USD", 100m, 70.9m), (depositLine.CurrencyCode, depositLine.DebitAmount, depositLine.BaseCurrencyDebitAmount));

        var refused = await new RecordBankTransferCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _clock).Handle(
            new RecordBankTransferCommand(usdBank.Value, jodBank.Value, _periodId, Date, 100m, null, null), CancellationToken.None);
        Assert.Equal("BankTransfer.ToAmountRequired", refused.FirstError.Code);

        var transfer = await new RecordBankTransferCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _clock).Handle(
            new RecordBankTransferCommand(usdBank.Value, jodBank.Value, _periodId, Date, 100m, null, null, ToAmount: 70.5m), CancellationToken.None);
        Assert.True(transfer.IsSuccess, transfer.IsFailure ? transfer.FirstError.Message : null);
        var lines = await LinesAsync(transfer.Value);
        Assert.Equal(70.5m, lines.Single(l => l.AccountId == _cashId).BaseCurrencyDebitAmount);
        Assert.Equal((100m, 70.5m), (lines.Single(l => l.AccountId == usdGl.Id).CreditAmount, lines.Single(l => l.AccountId == usdGl.Id).BaseCurrencyCreditAmount));
    }
}
