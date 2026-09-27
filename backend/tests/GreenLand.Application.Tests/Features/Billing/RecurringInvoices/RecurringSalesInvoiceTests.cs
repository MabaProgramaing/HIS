using GreenLand.Application.Features.Billing.RecurringInvoices;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Billing.RecurringInvoices;

/// <summary>Spec §82 recurring sales invoices: each due occurrence raised once, priced like a keyed invoice, posted when
/// the schedule says so.</summary>
public class RecurringSalesInvoiceTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 3, 15, 3, 0, 0, TimeSpan.Zero));
    private readonly Guid _customerId;

    public RecurringSalesInvoiceTests()
    {
        var db = _fixture.DbContext;
        var customer = Customer.Create("CUST1", "Acme Clinics", null, 0m, 30);
        var year = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Service Revenue", AccountType.Revenue, isPostingAccount: true);

        db.Currencies.Add(Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true));
        db.Customers.Add(customer);
        db.FiscalYears.Add(year);
        db.FiscalPeriods.AddRange(
            FiscalPeriod.Create(year.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31)),
            FiscalPeriod.Create(year.Id, "February", new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 28)),
            FiscalPeriod.Create(year.Id, "March", new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31)));
        db.Accounts.AddRange(receivable, revenue);
        db.PostingRules.Add(PostingRule.Create(PostingRuleEvents.SalesInvoicePosted, receivable.Id, revenue.Id, null));
        db.SaveChanges();

        _customerId = customer.Id;
        db.ChangeTracker.Clear();
    }

    public void Dispose() => _fixture.Dispose();

    private async Task<Guid> ScheduleAsync(bool autoPost = false, int? maxOccurrences = null)
    {
        var result = await new CreateRecurringSalesInvoiceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork).Handle(
            new CreateRecurringSalesInvoiceCommand(
                "MAINT", "Monthly maintenance", _customerId, null,
                [new RecurringSalesInvoiceLineInput(null, "Equipment maintenance", 1m, 250m)],
                RecurrenceFrequency.Monthly, 1, new DateOnly(2026, 1, 10), MaxOccurrences: maxOccurrences, AutoPost: autoPost),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    private RecurringSalesInvoiceGenerator Generator() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _clock, new FakeCurrentUserService(), NullLogger<RecurringSalesInvoiceGenerator>.Instance);

    /// <summary>The validators run in the request pipeline, which handler tests skip.</summary>
    [Fact]
    public void Validators_AcceptAGoodScheduleAndRejectABadLine()
    {
        RecurringSalesInvoiceLineInput good = new(null, "Maintenance", 1m, 100m);
        RecurringSalesInvoiceLineInput bad = new(null, null, 0m, 100m);

        Assert.True(new CreateRecurringSalesInvoiceCommandValidator().Validate(new CreateRecurringSalesInvoiceCommand(
            "M", "Maintenance", Guid.NewGuid(), null, [good], RecurrenceFrequency.Monthly, 1, new DateOnly(2026, 1, 1))).IsValid);

        var result = new UpdateRecurringSalesInvoiceCommandValidator().Validate(new UpdateRecurringSalesInvoiceCommand(
            Guid.NewGuid(), "Maintenance", null, [bad], RecurrenceFrequency.Monthly, 1, new DateOnly(2026, 1, 1)));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName.StartsWith("Lines[0]"));
    }

    [Fact]
    public async Task EveryDueOccurrence_IsRaisedOnce_AsADraftInItsOwnPeriod()
    {
        var id = await ScheduleAsync();

        var first = await Generator().GenerateDueAsync(CancellationToken.None);
        var second = await Generator().GenerateDueAsync(CancellationToken.None);

        Assert.Equal(3, first.Generated);
        Assert.Empty(first.Skipped);
        Assert.Equal(0, second.Generated);

        _fixture.DbContext.ChangeTracker.Clear();
        var invoices = await _fixture.DbContext.SalesInvoices.AsNoTracking().OrderBy(i => i.InvoiceDate).ToListAsync();
        Assert.Equal([new DateOnly(2026, 1, 10), new DateOnly(2026, 2, 10), new DateOnly(2026, 3, 10)], invoices.Select(i => i.InvoiceDate));
        Assert.All(invoices, i => Assert.Equal(SalesInvoiceStatus.Draft, i.Status));
        Assert.All(invoices, i => Assert.Equal(250m, i.Amount));
        Assert.Equal(3, invoices.Select(i => i.FiscalPeriodId).Distinct().Count());

        var recurring = await _fixture.DbContext.RecurringSalesInvoices.AsNoTracking().FirstAsync(r => r.Id == id);
        Assert.Equal(new DateOnly(2026, 4, 10), recurring.NextRunDate);
        Assert.Equal(3, await _fixture.DbContext.RecurringSalesInvoiceRuns.CountAsync());
    }

    [Fact]
    public async Task AutoPost_PostsEachInvoice_AndAnOccurrenceLimitCompletesTheSchedule()
    {
        var id = await ScheduleAsync(autoPost: true, maxOccurrences: 2);

        var result = await Generator().GenerateDueAsync(CancellationToken.None);

        Assert.Equal(2, result.Generated);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.All(await _fixture.DbContext.SalesInvoices.AsNoTracking().ToListAsync(), i => Assert.Equal(SalesInvoiceStatus.Posted, i.Status));
        var recurring = await _fixture.DbContext.RecurringSalesInvoices.AsNoTracking().FirstAsync(r => r.Id == id);
        Assert.Equal(RecurringJournalStatus.Completed, recurring.Status);
    }

    [Fact]
    public async Task Update_ChangesWhatLaterOccurrencesBill()
    {
        var id = await ScheduleAsync(maxOccurrences: 3);
        _clock.UtcNow = new DateTimeOffset(2026, 1, 20, 3, 0, 0, TimeSpan.Zero);
        await Generator().GenerateDueAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var updated = await new UpdateRecurringSalesInvoiceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork).Handle(
            new UpdateRecurringSalesInvoiceCommand(id, "Monthly maintenance", null,
                [new RecurringSalesInvoiceLineInput(null, "Equipment maintenance", 1m, 300m)], RecurrenceFrequency.Monthly, 1, new DateOnly(2026, 1, 10),
                MaxOccurrences: 3),
            CancellationToken.None);
        Assert.True(updated.IsSuccess, updated.IsFailure ? updated.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        _clock.UtcNow = new DateTimeOffset(2026, 2, 20, 3, 0, 0, TimeSpan.Zero);
        await Generator().GenerateDueAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var amounts = await _fixture.DbContext.SalesInvoices.AsNoTracking().OrderBy(i => i.InvoiceDate).Select(i => i.Amount).ToListAsync();
        Assert.Equal([250m, 300m], amounts);
    }

    [Fact]
    public async Task AnOccurrenceWithNoOpenPeriod_IsReportedAndRaisesNothing()
    {
        await ScheduleAsync();
        _clock.UtcNow = new DateTimeOffset(2026, 5, 15, 3, 0, 0, TimeSpan.Zero);

        var result = await Generator().GenerateDueAsync(CancellationToken.None);

        // January to March raise; April has no fiscal period, so the schedule stops there for now.
        Assert.Equal(3, result.Generated);
        Assert.Single(result.Skipped);
        Assert.Contains("No fiscal period open", result.Skipped[0]);
    }
}
