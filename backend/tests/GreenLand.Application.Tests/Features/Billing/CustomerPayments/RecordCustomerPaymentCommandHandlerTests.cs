using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerPayment;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.CustomerPayments;

public class RecordCustomerPaymentCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _customerId;
    private readonly Guid _invoiceAId;
    private readonly Guid _invoiceBId;
    private readonly Guid _cashAccountId;
    private readonly Guid _receivableAccountId;
    private readonly Guid _fiscalPeriodId;

    public RecordCustomerPaymentCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var customer = Customer.Create("CUST1", "Acme Corp", null, 5000m, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);

        var invoiceA = TestInvoices.Sales(
            id => $"INV-{id:N}", customer.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 15), receivable.Id, revenue.Id, 500m);
        invoiceA.MarkPosted(Guid.NewGuid());

        var invoiceB = TestInvoices.Sales(
            id => $"INV-{id:N}", customer.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 16), receivable.Id, revenue.Id, 300m);
        invoiceB.MarkPosted(Guid.NewGuid());

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(receivable, revenue, cash);
        _fixture.DbContext.SalesInvoices.AddRange(invoiceA, invoiceB);
        _fixture.DbContext.SaveChanges();

        _customerId = customer.Id;
        _invoiceAId = invoiceA.Id;
        _invoiceBId = invoiceB.Id;
        _cashAccountId = cash.Id;
        _receivableAccountId = receivable.Id;
        _fiscalPeriodId = fiscalPeriod.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private RecordCustomerPaymentCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    /// <summary>Cash counted in 0.05 coins, a 10.02 invoice, and accounts for the rounding difference.</summary>
    private async Task<(Guid InvoiceId, Guid LossId, Guid GainId)> CashRoundingAsync()
    {
        var loss = Account.Create("6900", "Cash rounding loss", AccountType.Expense, isPostingAccount: true);
        var gain = Account.Create("4900", "Cash rounding gain", AccountType.Revenue, isPostingAccount: true);
        var policy = RoundingPolicy.Create(RoundingRules.Default);
        policy.SetCashRounding(0.05m);
        var invoice = TestInvoices.Sales(
            id => $"INV-{id:N}", _customerId, _fiscalPeriodId, new DateOnly(2026, 1, 17), _receivableAccountId,
            (await _fixture.DbContext.Accounts.FirstAsync(a => a.Code == "4000")).Id, 10.02m);
        invoice.MarkPosted(Guid.NewGuid());

        _fixture.DbContext.Accounts.AddRange(loss, gain);
        _fixture.DbContext.RoundingPolicies.Add(policy);
        _fixture.DbContext.PostingRules.Add(PostingRule.Create(PostingRuleEvents.CashRoundingDifference, loss.Id, gain.Id, null));
        _fixture.DbContext.SalesInvoices.Add(invoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return (invoice.Id, loss.Id, gain.Id);
    }

    [Theory]
    [InlineData(10.00, 0.02)]
    [InlineData(10.05, -0.03)]
    public async Task CashRounding_SettlesTheInvoiceInFull_AndBooksTheDifference(decimal cash, decimal rounding)
    {
        var (invoiceId, lossId, gainId) = await CashRoundingAsync();

        var result = await CreateHandler().Handle(
            new RecordCustomerPaymentCommand(_customerId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, null,
                [new CustomerPaymentAllocationInput(invoiceId, cash)], ApplyCashRounding: true),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var invoice = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == invoiceId);
        Assert.Equal(SalesInvoiceStatus.Paid, invoice.Status);

        var payment = await _fixture.DbContext.CustomerPayments.Include(p => p.Allocations).FirstAsync(p => p.Id == result.Value);
        Assert.Equal(10.02m, Assert.Single(payment.Allocations).Amount);
        Assert.Equal(rounding, payment.CashRoundingDifference);

        var entry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == payment.JournalEntryId);
        Assert.Equal(cash, entry.Lines.Single(l => l.AccountId == _cashAccountId).DebitAmount);
        Assert.Equal(10.02m, entry.Lines.Single(l => l.AccountId == _receivableAccountId).CreditAmount);
        Assert.Equal(Math.Max(rounding, 0m), entry.Lines.Where(l => l.AccountId == lossId).Sum(l => l.DebitAmount));
        Assert.Equal(Math.Max(-rounding, 0m), entry.Lines.Where(l => l.AccountId == gainId).Sum(l => l.CreditAmount));
    }

    [Fact]
    public async Task CashRounding_NotAsked_LeavesTheCentsOpen()
    {
        var (invoiceId, _, _) = await CashRoundingAsync();

        var result = await CreateHandler().Handle(
            new RecordCustomerPaymentCommand(_customerId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, null,
                [new CustomerPaymentAllocationInput(invoiceId, 10.00m)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        var invoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().FirstAsync(i => i.Id == invoiceId);
        Assert.Equal(SalesInvoiceStatus.PartiallyPaid, invoice.Status);
        Assert.Equal(0.02m, invoice.Balance);
    }

    [Fact]
    public async Task CashRounding_ADifferenceOfACoinOrMore_IsAPartPaymentNotRounding()
    {
        var (invoiceId, _, _) = await CashRoundingAsync();

        var result = await CreateHandler().Handle(
            new RecordCustomerPaymentCommand(_customerId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, null,
                [new CustomerPaymentAllocationInput(invoiceId, 9.95m)], ApplyCashRounding: true),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        var invoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().FirstAsync(i => i.Id == invoiceId);
        Assert.Equal(0.07m, invoice.Balance);
    }

    [Fact]
    public async Task Handle_SingleAllocation_RecordsPaymentAndMarksInvoicePaid()
    {
        var command = new RecordCustomerPaymentCommand(_customerId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, "Full settlement",
            [new CustomerPaymentAllocationInput(_invoiceAId, 500m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var invoice = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == _invoiceAId);
        Assert.Equal(SalesInvoiceStatus.Paid, invoice.Status);

        var payment = await _fixture.DbContext.CustomerPayments.Include(p => p.Allocations).FirstAsync(p => p.Id == result.Value);
        Assert.Equal(500m, payment.Amount);
        Assert.Single(payment.Allocations);

        var journalEntry = await _fixture.DbContext.JournalEntries
            .Include(e => e.Lines)
            .FirstAsync(e => e.Id == payment.JournalEntryId);

        Assert.Equal(JournalEntryStatus.Posted, journalEntry.Status);
        Assert.Equal("CustomerPayment", journalEntry.SourceType);
        Assert.Equal(_invoiceAId, journalEntry.SourceId);
        Assert.Equal(2, journalEntry.Lines.Count);
    }

    [Fact]
    public async Task Handle_MultipleAllocations_SettlesBothInvoicesWithOneBalancedJournalEntry()
    {
        var command = new RecordCustomerPaymentCommand(_customerId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, "Batch settlement",
            [new CustomerPaymentAllocationInput(_invoiceAId, 500m), new CustomerPaymentAllocationInput(_invoiceBId, 300m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var invoiceA = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == _invoiceAId);
        var invoiceB = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == _invoiceBId);
        Assert.Equal(SalesInvoiceStatus.Paid, invoiceA.Status);
        Assert.Equal(SalesInvoiceStatus.Paid, invoiceB.Status);

        var payment = await _fixture.DbContext.CustomerPayments.Include(p => p.Allocations).FirstAsync(p => p.Id == result.Value);
        Assert.Equal(800m, payment.Amount);
        Assert.Equal(2, payment.Allocations.Count);

        var journalEntry = await _fixture.DbContext.JournalEntries
            .Include(e => e.Lines)
            .FirstAsync(e => e.Id == payment.JournalEntryId);

        Assert.Null(journalEntry.SourceId);
        Assert.Equal(3, journalEntry.Lines.Count);

        var cashLine = journalEntry.Lines.Single(l => l.AccountId == _cashAccountId);
        Assert.Equal(800m, cashLine.DebitAmount);

        var receivableLines = journalEntry.Lines.Where(l => l.AccountId == _receivableAccountId).ToList();
        Assert.Equal(800m, receivableLines.Sum(l => l.CreditAmount));
    }

    [Fact]
    public async Task Handle_AllocationExceedingBalance_Fails()
    {
        var command = new RecordCustomerPaymentCommand(_customerId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, null,
            [new CustomerPaymentAllocationInput(_invoiceAId, 600m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerPayment.ExceedsBalance", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_AlreadyPaidInvoice_Fails()
    {
        await CreateHandler().Handle(new RecordCustomerPaymentCommand(_customerId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, null,
            [new CustomerPaymentAllocationInput(_invoiceAId, 500m)]), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new RecordCustomerPaymentCommand(_customerId, _fiscalPeriodId, new DateOnly(2026, 1, 21), _cashAccountId, null,
            [new CustomerPaymentAllocationInput(_invoiceAId, 1m)]), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerPayment.InvoiceNotPosted", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ClosedFiscalPeriod_Fails()
    {
        var fiscalPeriod = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == _fiscalPeriodId);
        fiscalPeriod.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new RecordCustomerPaymentCommand(_customerId, _fiscalPeriodId, new DateOnly(2026, 1, 20), _cashAccountId, null,
            [new CustomerPaymentAllocationInput(_invoiceAId, 500m)]), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CustomerPayment.PeriodClosed", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
