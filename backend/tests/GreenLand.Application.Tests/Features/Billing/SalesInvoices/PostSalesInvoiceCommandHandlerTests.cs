using GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.SalesInvoices;

public class PostSalesInvoiceCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _invoiceId;
    private readonly Guid _receivableAccountId;
    private readonly Guid _revenueAccountId;
    private readonly Guid _fiscalPeriodId;

    public PostSalesInvoiceCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var customer = Customer.Create("CUST1", "Acme Corp", null, 5000m, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);

        var invoice = SalesInvoice.Create(
            id => $"INV-{id:N}"[..8], customer.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 15), receivable.Id, revenue.Id, 500m, "Consulting");

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(receivable, revenue);
        _fixture.DbContext.SalesInvoices.Add(invoice);
        _fixture.DbContext.SaveChanges();

        _invoiceId = invoice.Id;
        _receivableAccountId = receivable.Id;
        _revenueAccountId = revenue.Id;
        _fiscalPeriodId = fiscalPeriod.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private PostSalesInvoiceCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    [Fact]
    public async Task Handle_DraftInvoice_PostsAndCreatesBalancedJournalEntry()
    {
        var result = await CreateHandler().Handle(new PostSalesInvoiceCommand(_invoiceId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var invoice = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == _invoiceId);
        Assert.Equal(SalesInvoiceStatus.Posted, invoice.Status);
        Assert.NotNull(invoice.JournalEntryId);

        var journalEntry = await _fixture.DbContext.JournalEntries
            .Include(e => e.Lines)
            .FirstAsync(e => e.Id == invoice.JournalEntryId);

        Assert.Equal(JournalEntryStatus.Posted, journalEntry.Status);
        Assert.Equal("SalesInvoice", journalEntry.SourceType);
        Assert.Equal(_invoiceId, journalEntry.SourceId);
        Assert.Equal(2, journalEntry.Lines.Count);

        var receivableLine = journalEntry.Lines.Single(l => l.AccountId == _receivableAccountId);
        var revenueLine = journalEntry.Lines.Single(l => l.AccountId == _revenueAccountId);

        Assert.Equal(500m, receivableLine.DebitAmount);
        Assert.Equal(0m, receivableLine.CreditAmount);
        Assert.Equal(0m, revenueLine.DebitAmount);
        Assert.Equal(500m, revenueLine.CreditAmount);
    }

    [Fact]
    public async Task Handle_AlreadyPostedInvoice_Fails()
    {
        await CreateHandler().Handle(new PostSalesInvoiceCommand(_invoiceId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new PostSalesInvoiceCommand(_invoiceId), CancellationToken.None);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task Handle_ClosedFiscalPeriod_Fails()
    {
        var fiscalPeriod = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == _fiscalPeriodId);
        fiscalPeriod.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new PostSalesInvoiceCommand(_invoiceId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SalesInvoice.PeriodClosed", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ExceedsCustomerCreditLimit_Fails()
    {
        var customer = Customer.Create("CUST2", "Small Credit Co", null, 300m, 30);
        var invoice = SalesInvoice.Create(
            id => $"INV-{id:N}", customer.Id, _fiscalPeriodId, new DateOnly(2026, 1, 15), _receivableAccountId, _revenueAccountId, 500m);
        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.SalesInvoices.Add(invoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new PostSalesInvoiceCommand(invoice.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SalesInvoice.CreditLimitExceeded", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_CreditLimitZero_TreatedAsUnlimited()
    {
        var customer = Customer.Create("CUST3", "No Limit Co", null, 0m, 30);
        var invoice = SalesInvoice.Create(
            id => $"INV-{id:N}", customer.Id, _fiscalPeriodId, new DateOnly(2026, 1, 15), _receivableAccountId, _revenueAccountId, 1_000_000m);
        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.SalesInvoices.Add(invoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new PostSalesInvoiceCommand(invoice.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Handle_CombinedWithExistingOutstandingInvoice_ExceedsLimit()
    {
        var customer = Customer.Create("CUST4", "Partial Room Co", null, 600m, 30);
        var firstInvoice = SalesInvoice.Create(
            id => $"INV-{id:N}", customer.Id, _fiscalPeriodId, new DateOnly(2026, 1, 10), _receivableAccountId, _revenueAccountId, 400m);
        var secondInvoice = SalesInvoice.Create(
            id => $"INV-{id:N}", customer.Id, _fiscalPeriodId, new DateOnly(2026, 1, 15), _receivableAccountId, _revenueAccountId, 300m);
        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.SalesInvoices.AddRange(firstInvoice, secondInvoice);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var firstResult = await CreateHandler().Handle(new PostSalesInvoiceCommand(firstInvoice.Id), CancellationToken.None);
        Assert.True(firstResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // The second invoice alone (300) is under the limit (600), but combined with the first
        // invoice's still-outstanding 400 it would bring the customer to 700 -- over the limit.
        var secondResult = await CreateHandler().Handle(new PostSalesInvoiceCommand(secondInvoice.Id), CancellationToken.None);

        Assert.True(secondResult.IsFailure);
        Assert.Equal("SalesInvoice.CreditLimitExceeded", secondResult.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
