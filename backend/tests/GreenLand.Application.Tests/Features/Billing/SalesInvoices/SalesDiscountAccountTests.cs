using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.IssueCustomerCreditNote;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.SalesInvoices;

/// <summary>Spec §11: with a sales discount account configured, revenue shows the undiscounted sale and the discount
/// shows on its own -- on the invoice, and in proportion on a credit note against it.</summary>
public class SalesDiscountAccountTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly FakeCurrentUserService _user = new() { UserId = Guid.NewGuid() };
    private readonly Guid _customerId;
    private readonly Guid _periodId;
    private readonly Guid _receivableId;
    private readonly Guid _revenueId;
    private readonly Guid _discountId;

    public SalesDiscountAccountTests()
    {
        var db = _fixture.DbContext;
        var customer = Customer.Create("CUST1", "Acme Clinics", null, 0m, 30);
        var year = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(year.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var discount = Account.Create("4050", "Sales Discounts", AccountType.Revenue, isPostingAccount: true);

        db.Currencies.Add(Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true));
        db.Customers.Add(customer);
        db.FiscalYears.Add(year);
        db.FiscalPeriods.Add(period);
        db.Accounts.AddRange(receivable, revenue, discount);
        db.PostingRules.Add(PostingRule.Create(PostingRuleEvents.SalesInvoicePosted, receivable.Id, revenue.Id, null));
        db.SaveChanges();

        (_customerId, _periodId, _receivableId, _revenueId, _discountId) = (customer.Id, period.Id, receivable.Id, revenue.Id, discount.Id);
        db.ChangeTracker.Clear();
    }

    public void Dispose() => _fixture.Dispose();

    private void UseDiscountAccount()
    {
        _fixture.DbContext.PostingRules.Add(PostingRule.Create(PostingRuleEvents.SalesDiscountGranted, _discountId, null, null));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>10 at 20 less 10%: 200 gross, 20 off, 180 net.</summary>
    private async Task<(Guid InvoiceId, JournalEntry Entry)> PostedInvoiceAsync()
    {
        var created = await new CreateSalesInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateSalesInvoiceCommand(_customerId, _periodId, new DateOnly(2026, 1, 10), null, null, null, null,
                [new SalesInvoiceLineInput(null, "Consulting", 10m, 20m, InvoiceDiscountType.Percentage, 10m, null, null, null)]),
            CancellationToken.None);
        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var posted = await new PostSalesInvoiceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _clock, _user)
            .Handle(new PostSalesInvoiceCommand(created.Value), CancellationToken.None);
        Assert.True(posted.IsSuccess, posted.IsFailure ? posted.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var invoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().FirstAsync(i => i.Id == created.Value);
        return (invoice.Id, await _fixture.DbContext.JournalEntries.AsNoTracking().Include(e => e.Lines).FirstAsync(e => e.Id == invoice.JournalEntryId));
    }

    [Fact]
    public async Task WithADiscountAccount_RevenueIsGross_AndTheDiscountIsDebitedApart()
    {
        UseDiscountAccount();

        var (_, entry) = await PostedInvoiceAsync();

        Assert.Equal(180m, entry.Lines.Single(l => l.AccountId == _receivableId).DebitAmount);
        Assert.Equal(200m, entry.Lines.Single(l => l.AccountId == _revenueId).CreditAmount);
        Assert.Equal(20m, entry.Lines.Single(l => l.AccountId == _discountId).DebitAmount);
    }

    [Fact]
    public async Task WithoutADiscountAccount_RevenueIsNet_AsBefore()
    {
        var (_, entry) = await PostedInvoiceAsync();

        Assert.Equal(180m, entry.Lines.Single(l => l.AccountId == _revenueId).CreditAmount);
        Assert.DoesNotContain(entry.Lines, l => l.AccountId == _discountId);
    }

    [Fact]
    public async Task ACreditNote_TakesBackTheSameShareOfTheDiscount()
    {
        UseDiscountAccount();
        var (invoiceId, _) = await PostedInvoiceAsync();

        var note = await new IssueCustomerCreditNoteCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _clock)
            .Handle(new IssueCustomerCreditNoteCommand(invoiceId, 90m, _periodId, new DateOnly(2026, 1, 20), null), CancellationToken.None);

        Assert.True(note.IsSuccess, note.IsFailure ? note.FirstError.Message : null);
        var stored = await _fixture.DbContext.CustomerCreditNotes.AsNoTracking().FirstAsync(n => n.Id == note.Value);
        var entry = await _fixture.DbContext.JournalEntries.AsNoTracking().Include(e => e.Lines).FirstAsync(e => e.Id == stored.JournalEntryId);

        Assert.Equal(100m, entry.Lines.Single(l => l.AccountId == _revenueId).DebitAmount);
        Assert.Equal(10m, entry.Lines.Single(l => l.AccountId == _discountId).CreditAmount);
        Assert.Equal(90m, entry.Lines.Single(l => l.AccountId == _receivableId).CreditAmount);
    }
}
