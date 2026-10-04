using GreenLand.Application.Features.Billing.CustomerPayments.Commands.CancelCustomerPayment;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerPayment;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.PostPurchaseInvoice;
using GreenLand.Application.Features.Billing.Reports.Queries.GetArAgingReport;
using GreenLand.Application.Features.Billing.Reports.Queries.GetArReconciliation;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.IssueCustomerCreditNote;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;
using GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierPayment;
using GreenLand.Application.Features.Billing.Tax.Queries.GetTaxReconciliation;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.SalesInvoices;

/// <summary>Invoices in a foreign currency (spec §44-46): drafted at the rate in force, posted with base-currency
/// equivalents that balance, settled at the payment-date rate with the difference booked as realized gain/loss.</summary>
public class MultiCurrencyInvoiceTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _receivableId;
    private readonly Guid _revenueId;
    private readonly Guid _outputTaxId;
    private readonly Guid _payableId;
    private readonly Guid _expenseId;
    private readonly Guid _cashId;
    private readonly Guid _gainId;
    private readonly Guid _lossId;
    private readonly Guid _vatId;
    private readonly Guid _customerId;
    private readonly Guid _localCustomerId;
    private readonly Guid _supplierId;

    private static readonly DateOnly InvoiceDate = new(2026, 1, 20);
    private static readonly DateOnly PaymentDate = new(2026, 1, 28);

    public MultiCurrencyInvoiceTests()
    {
        // JOD is the base currency, kept to three decimals; one US dollar is worth 0.709 JOD until the 25th, 0.72 after.
        var jod = Currency.Create("JOD", "Jordanian Dinar", "JD", 3, isBaseCurrency: true);
        var usd = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: false);
        var customer = Customer.Create("CUST1", "Acme Corp", null, 0m, 30);
        customer.SetCurrency("USD");
        var localCustomer = Customer.Create("CUST2", "Local Co", null, 0m, 30);
        var supplier = Supplier.Create("SUP1", "Acme Supplies", null, 30);
        supplier.SetCurrency("USD");
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var outputTax = Account.Create("2300", "VAT Payable", AccountType.Liability, isPostingAccount: true);
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Operating Expense", AccountType.Expense, isPostingAccount: true);
        var cash = Account.Create("1000", "Bank", AccountType.Asset, isPostingAccount: true);
        var gain = Account.Create("4900", "Exchange Gain", AccountType.Revenue, isPostingAccount: true);
        var loss = Account.Create("5900", "Exchange Loss", AccountType.Expense, isPostingAccount: true);
        var vat = TaxCode.Create("VAT15", "Standard VAT", 15m, new DateOnly(2026, 1, 1), null);

        _fixture.DbContext.Currencies.AddRange(jod, usd);
        _fixture.DbContext.ExchangeRates.AddRange(
            ExchangeRate.Create("USD", 0.709m, new DateOnly(2026, 1, 1), ExchangeRateSource.Manual),
            ExchangeRate.Create("USD", 0.72m, new DateOnly(2026, 1, 25), ExchangeRateSource.Manual));
        _fixture.DbContext.Customers.AddRange(customer, localCustomer);
        _fixture.DbContext.BillingSuppliers.Add(supplier);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(receivable, revenue, outputTax, payable, expense, cash, gain, loss);
        _fixture.DbContext.TaxCodes.Add(vat);
        _fixture.DbContext.PostingRules.Add(PostingRule.Create(PostingRuleEvents.ExchangeDifferenceRealized, loss.Id, gain.Id, null));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _fiscalPeriodId = fiscalPeriod.Id;
        _receivableId = receivable.Id;
        _revenueId = revenue.Id;
        _outputTaxId = outputTax.Id;
        _payableId = payable.Id;
        _expenseId = expense.Id;
        _cashId = cash.Id;
        _gainId = gain.Id;
        _lossId = loss.Id;
        _vatId = vat.Id;
        _customerId = customer.Id;
        _localCustomerId = localCustomer.Id;
        _supplierId = supplier.Id;
    }

    public void Dispose() => _fixture.Dispose();

    private async Task<GreenLand.Application.Common.Models.Result<Guid>> CreateInvoiceAsync(
        Guid customerId, decimal unitPrice, string? currencyCode = null, decimal? exchangeRate = null)
    {
        var result = await new CreateSalesInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateSalesInvoiceCommand(
                customerId, _fiscalPeriodId, InvoiceDate, _receivableId, _revenueId, _outputTaxId, null,
                [new SalesInvoiceLineInput(null, "Consultation", 1m, unitPrice, null, 0m, null, _vatId, null)],
                CurrencyCode: currencyCode, ExchangeRate: exchangeRate),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        return result;
    }

    /// <summary>1,000 USD at 15% VAT: 1,150 USD, drafted and posted at 0.709.</summary>
    private async Task<Guid> PostUsdInvoiceAsync()
    {
        var created = await CreateInvoiceAsync(_customerId, 1000m);
        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);

        var posted = await new PostSalesInvoiceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider(), new FakeCurrentUserService())
            .Handle(new PostSalesInvoiceCommand(created.Value), CancellationToken.None);
        Assert.True(posted.IsSuccess, posted.IsFailure ? posted.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        return created.Value;
    }

    private async Task<GreenLand.Application.Common.Models.Result<Guid>> PayAsync(Guid invoiceId, decimal amount, decimal? exchangeRate = null, Guid? customerId = null)
    {
        var result = await new RecordCustomerPaymentCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new RecordCustomerPaymentCommand(
                customerId ?? _customerId, _fiscalPeriodId, PaymentDate, _cashId, null,
                [new CustomerPaymentAllocationInput(invoiceId, amount)], ExchangeRate: exchangeRate), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        return result;
    }

    private Task<SalesInvoice> InvoiceAsync(Guid id) => _fixture.DbContext.SalesInvoices.AsNoTracking().SingleAsync(i => i.Id == id);

    private async Task<JournalEntry> EntryAsync(Guid id) =>
        await _fixture.DbContext.JournalEntries.AsNoTracking().Include(e => e.Lines).SingleAsync(e => e.Id == id);

    private static void AssertBalancedInBase(JournalEntry entry) =>
        Assert.Equal(entry.Lines.Sum(l => l.BaseCurrencyDebitAmount), entry.Lines.Sum(l => l.BaseCurrencyCreditAmount));

    [Fact]
    public async Task DraftingForACustomerWithACurrency_UsesThatCurrencyAndTheRateInForceOnTheInvoiceDate()
    {
        var created = await CreateInvoiceAsync(_customerId, 1000m);

        var invoice = await InvoiceAsync(created.Value);
        Assert.Equal("USD", invoice.CurrencyCode);
        Assert.Equal(0.709m, invoice.ExchangeRate);
        Assert.Equal(new DateOnly(2026, 1, 1), invoice.ExchangeRateDate);
        Assert.Equal(ExchangeRateSource.Manual, invoice.ExchangeRateSource);
        Assert.Equal(1150m, invoice.Amount);
    }

    [Fact]
    public async Task DraftingForALocalCustomer_StaysInTheBaseCurrencyAtRateOne()
    {
        var created = await CreateInvoiceAsync(_localCustomerId, 100m);

        var invoice = await InvoiceAsync(created.Value);
        Assert.Equal("JOD", invoice.CurrencyCode);
        Assert.Equal(1m, invoice.ExchangeRate);
        Assert.Null(invoice.ExchangeRateSource);
        Assert.False(invoice.IsForeignCurrency);
    }

    [Fact]
    public async Task DraftingWithARateByHand_RecordsItAsManual_AndARateCanBeRefusedForTheBaseCurrency()
    {
        var manual = await CreateInvoiceAsync(_customerId, 10m, exchangeRate: 0.7123m);
        Assert.Equal(0.7123m, (await InvoiceAsync(manual.Value)).ExchangeRate);

        var baseWithRate = await CreateInvoiceAsync(_localCustomerId, 10m, exchangeRate: 0.5m);
        Assert.True(baseWithRate.IsFailure);
        Assert.Equal("DocumentCurrency.BaseCurrencyRate", baseWithRate.FirstError.Code);
    }

    [Fact]
    public async Task DraftingInACurrencyWithNoRate_IsRefused()
    {
        _fixture.DbContext.Currencies.Add(Currency.Create("EUR", "Euro", "€", 2, isBaseCurrency: false));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var created = await CreateInvoiceAsync(_customerId, 10m, currencyCode: "EUR");

        Assert.True(created.IsFailure);
        Assert.Equal("DocumentCurrency.NoExchangeRate", created.FirstError.Code);
    }

    [Fact]
    public async Task Posting_BooksTheForeignAmountsWithBaseEquivalentsThatBalance_AndTaxInTheBaseCurrency()
    {
        var invoiceId = await PostUsdInvoiceAsync();

        var invoice = await InvoiceAsync(invoiceId);
        Assert.Equal(815.35m, invoice.BaseAmount);
        Assert.Equal(815.35m, invoice.BaseBalance);

        var entry = await EntryAsync(invoice.JournalEntryId!.Value);
        AssertBalancedInBase(entry);
        Assert.All(entry.Lines, l => Assert.Equal("USD", l.CurrencyCode));
        Assert.All(entry.Lines, l => Assert.Equal(0.709m, l.ExchangeRate));

        var receivable = entry.Lines.Single(l => l.AccountId == _receivableId);
        Assert.Equal(1150m, receivable.DebitAmount);
        Assert.Equal(815.35m, receivable.BaseCurrencyDebitAmount);

        var tax = entry.Lines.Single(l => l.AccountId == _outputTaxId);
        Assert.Equal(150m, tax.CreditAmount);
        Assert.Equal(106.35m, tax.BaseCurrencyCreditAmount);
        Assert.Equal(709m, entry.Lines.Single(l => l.AccountId == _revenueId).BaseCurrencyCreditAmount);

        // The tax return is in the base currency: 1,000 USD at 0.709 is 709 JOD taxable, 106.35 JOD tax.
        var taxTransaction = await _fixture.DbContext.TaxTransactions.AsNoTracking().SingleAsync();
        Assert.Equal(709m, taxTransaction.TaxableAmount);
        Assert.Equal(106.35m, taxTransaction.TaxAmount);

        var taxReconciliation = (await new GetTaxReconciliationQueryHandler(_fixture.DbContext)
            .Handle(new GetTaxReconciliationQuery(), CancellationToken.None)).Value;
        Assert.Equal(0m, taxReconciliation.TotalDifference);
    }

    [Fact]
    public async Task PayingInFullAtAHigherRate_ClearsTheReceivableAtTheBookedRate_AndPostsTheExchangeGain()
    {
        var invoiceId = await PostUsdInvoiceAsync();

        var paid = await PayAsync(invoiceId, 1150m);
        Assert.True(paid.IsSuccess, paid.IsFailure ? paid.FirstError.Message : null);

        var payment = await _fixture.DbContext.CustomerPayments.AsNoTracking().Include(p => p.Allocations).SingleAsync();
        Assert.Equal("USD", payment.CurrencyCode);
        Assert.Equal(0.72m, payment.ExchangeRate);
        Assert.Equal(12.65m, payment.RealizedExchangeDifference);
        Assert.Equal(815.35m, payment.Allocations.Single().BaseAmount);

        var entry = await EntryAsync(payment.JournalEntryId);
        AssertBalancedInBase(entry);
        Assert.Equal(828m, entry.Lines.Single(l => l.AccountId == _cashId).BaseCurrencyDebitAmount);
        var receivable = entry.Lines.Single(l => l.AccountId == _receivableId);
        Assert.Equal(815.35m, receivable.BaseCurrencyCreditAmount);
        Assert.Equal(0.709m, receivable.ExchangeRate);
        var gainLine = entry.Lines.Single(l => l.AccountId == _gainId);
        Assert.Equal(12.65m, gainLine.BaseCurrencyCreditAmount);
        Assert.Equal("JOD", gainLine.CurrencyCode);

        var invoice = await InvoiceAsync(invoiceId);
        Assert.Equal(SalesInvoiceStatus.Paid, invoice.Status);
        Assert.Equal(0m, invoice.BaseBalance);
    }

    [Fact]
    public async Task PartialPayments_EachRealizeTheirOwnDifference_AndTheLastClearsExactlyTheRest()
    {
        var invoiceId = await PostUsdInvoiceAsync();

        Assert.True((await PayAsync(invoiceId, 500m)).IsSuccess);

        // Half-way, the subledger's open base balance equals what the receivable account still carries.
        var reconciliation = (await new GetArReconciliationQueryHandler(_fixture.DbContext)
            .Handle(new GetArReconciliationQuery(), CancellationToken.None)).Value;
        Assert.Equal(460.85m, reconciliation.TotalSubledgerBalance);
        Assert.Equal(0m, reconciliation.TotalDifference);

        var last = await PayAsync(invoiceId, 650m, exchangeRate: 0.7m);
        Assert.True(last.IsSuccess, last.IsFailure ? last.FirstError.Message : null);

        var payments = await _fixture.DbContext.CustomerPayments.AsNoTracking().OrderBy(p => p.ExchangeRate).ToListAsync();
        Assert.Equal(-5.85m, payments[0].RealizedExchangeDifference);
        Assert.Equal(ExchangeRateSource.Manual, payments[0].ExchangeRateSource);
        Assert.Equal(5.5m, payments[1].RealizedExchangeDifference);

        var lossEntry = await EntryAsync(payments[0].JournalEntryId);
        AssertBalancedInBase(lossEntry);
        Assert.Equal(5.85m, lossEntry.Lines.Single(l => l.AccountId == _lossId).BaseCurrencyDebitAmount);
        Assert.Equal(460.85m, lossEntry.Lines.Single(l => l.AccountId == _receivableId).BaseCurrencyCreditAmount);

        Assert.Equal(0m, (await InvoiceAsync(invoiceId)).BaseBalance);
    }

    [Fact]
    public async Task CancellingAPayment_PutsBackExactlyTheBaseAmountItCleared()
    {
        var invoiceId = await PostUsdInvoiceAsync();
        await PayAsync(invoiceId, 500m);
        var paymentId = (await _fixture.DbContext.CustomerPayments.AsNoTracking().SingleAsync()).Id;

        var cancelled = await new CancelCustomerPaymentCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new CancelCustomerPaymentCommand(paymentId, _fiscalPeriodId, PaymentDate, null), CancellationToken.None);
        Assert.True(cancelled.IsSuccess, cancelled.IsFailure ? cancelled.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var invoice = await InvoiceAsync(invoiceId);
        Assert.Equal(1150m, invoice.Balance);
        Assert.Equal(815.35m, invoice.BaseBalance);
        AssertBalancedInBase(await EntryAsync(cancelled.Value));
    }

    [Fact]
    public async Task AnExchangeDifferenceWithNoPostingRule_IsRefused()
    {
        var invoiceId = await PostUsdInvoiceAsync();
        _fixture.DbContext.PostingRules.RemoveRange(_fixture.DbContext.PostingRules);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var paid = await PayAsync(invoiceId, 100m);

        Assert.True(paid.IsFailure);
        Assert.Equal("DocumentCurrency.NoExchangeDifferenceAccounts", paid.FirstError.Code);
        Assert.Equal(1150m, (await InvoiceAsync(invoiceId)).Balance);
    }

    [Fact]
    public async Task OnePaymentAcrossInvoicesInDifferentCurrencies_IsRefused()
    {
        var usdInvoiceId = await PostUsdInvoiceAsync();
        var jodInvoice = await CreateInvoiceAsync(_customerId, 100m, currencyCode: "JOD");
        await new PostSalesInvoiceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider(), new FakeCurrentUserService())
            .Handle(new PostSalesInvoiceCommand(jodInvoice.Value), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new RecordCustomerPaymentCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new RecordCustomerPaymentCommand(
                _customerId, _fiscalPeriodId, PaymentDate, _cashId, null,
                [new CustomerPaymentAllocationInput(usdInvoiceId, 10m), new CustomerPaymentAllocationInput(jodInvoice.Value, 10m)]), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerPayment.MixedCurrencies", result.FirstError.Code);
    }

    [Fact]
    public async Task ACreditNote_ReversesAtTheInvoiceRate_WithTaxInBothCurrencies()
    {
        var invoiceId = await PostUsdInvoiceAsync();

        var result = await new IssueCustomerCreditNoteCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new IssueCustomerCreditNoteCommand(invoiceId, 575m, _fiscalPeriodId, PaymentDate, null), CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var note = await _fixture.DbContext.CustomerCreditNotes.AsNoTracking().SingleAsync();
        Assert.Equal(75m, note.TaxAmount);
        Assert.Equal(407.675m, note.BaseAmount);

        var entry = await EntryAsync(note.JournalEntryId);
        AssertBalancedInBase(entry);
        Assert.Equal(53.175m, entry.Lines.Single(l => l.AccountId == _outputTaxId).BaseCurrencyDebitAmount);
        Assert.Equal(75m, entry.Lines.Single(l => l.AccountId == _outputTaxId).DebitAmount);
        Assert.Equal(354.5m, entry.Lines.Single(l => l.AccountId == _revenueId).BaseCurrencyDebitAmount);

        var invoice = await InvoiceAsync(invoiceId);
        Assert.Equal(575m, invoice.Balance);
        Assert.Equal(407.675m, invoice.BaseBalance);

        var taxReconciliation = (await new GetTaxReconciliationQueryHandler(_fixture.DbContext)
            .Handle(new GetTaxReconciliationQuery(), CancellationToken.None)).Value;
        Assert.Equal(0m, taxReconciliation.TotalDifference);
    }

    [Fact]
    public async Task Aging_AddsUpOpenBalancesInTheBaseCurrency()
    {
        await PostUsdInvoiceAsync();

        var aging = (await new GetArAgingReportQueryHandler(_fixture.DbContext, new FakeDateTimeProvider())
            .Handle(new GetArAgingReportQuery(InvoiceDate), CancellationToken.None)).Value;

        Assert.Equal(815.35m, aging.Totals.Total);
    }

    [Fact]
    public async Task APurchaseInvoiceInTheSuppliersCurrency_PaidAtAHigherRate_RealizesALoss()
    {
        var invoice = PurchaseInvoice.Create(
            id => $"PI-{id:N}"[..10], _supplierId, _fiscalPeriodId, InvoiceDate, _payableId, _expenseId,
            currency: new DocumentCurrency("USD", 0.709m, new DateOnly(2026, 1, 1), ExchangeRateSource.Manual));
        invoice.SetLines([new InvoiceLineDraft(null, "Gloves", 10m, 20m)]);
        _fixture.DbContext.PurchaseInvoices.Add(invoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var posted = await new PostPurchaseInvoiceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new PostPurchaseInvoiceCommand(invoice.Id), CancellationToken.None);
        Assert.True(posted.IsSuccess, posted.IsFailure ? posted.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var paid = await new RecordSupplierPaymentCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider())
            .Handle(new RecordSupplierPaymentCommand(
                _supplierId, _fiscalPeriodId, PaymentDate, _cashId, null, [new SupplierPaymentAllocationInput(invoice.Id, 200m)]), CancellationToken.None);
        Assert.True(paid.IsSuccess, paid.IsFailure ? paid.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        // Owed 200 USD booked at 141.80 JOD, paid 144.00 JOD: a 2.20 loss.
        var payment = await _fixture.DbContext.SupplierPayments.AsNoTracking().SingleAsync();
        Assert.Equal(-2.2m, payment.RealizedExchangeDifference);

        var entry = await EntryAsync(payment.JournalEntryId);
        AssertBalancedInBase(entry);
        Assert.Equal(141.8m, entry.Lines.Single(l => l.AccountId == _payableId).BaseCurrencyDebitAmount);
        Assert.Equal(144m, entry.Lines.Single(l => l.AccountId == _cashId).BaseCurrencyCreditAmount);
        Assert.Equal(2.2m, entry.Lines.Single(l => l.AccountId == _lossId).BaseCurrencyDebitAmount);
    }
}
