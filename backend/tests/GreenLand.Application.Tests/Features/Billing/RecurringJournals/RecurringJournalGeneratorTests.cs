using GreenLand.Application.Features.Billing.RecurringJournals;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Billing.RecurringJournals;

/// <summary>Spec §82, §177, §164: due occurrences become journal entries exactly once, however often generation runs.</summary>
public class RecurringJournalGeneratorTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 3, 10, 2, 0, 0, TimeSpan.Zero));
    private readonly Guid _rentId;
    private readonly Guid _bankId;

    public RecurringJournalGeneratorTests()
    {
        var db = _fixture.DbContext;
        var year = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var rent = Account.Create("6100", "Rent Expense", AccountType.Expense, isPostingAccount: true);
        var bank = Account.Create("1010", "Bank", AccountType.Asset, isPostingAccount: true);

        db.Currencies.Add(Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true));
        db.FiscalYears.Add(year);

        for (var month = 1; month <= 3; month++)
        {
            var start = new DateOnly(2026, month, 1);
            db.FiscalPeriods.Add(FiscalPeriod.Create(year.Id, start.ToString("MMMM"), start, start.AddMonths(1).AddDays(-1)));
        }

        db.Accounts.AddRange(rent, bank);
        db.SaveChanges();
        db.ChangeTracker.Clear();

        _rentId = rent.Id;
        _bankId = bank.Id;
    }

    public void Dispose() => _fixture.Dispose();

    private RecurringJournalGenerator Generator() => new(_fixture.DbContext, _fixture.UnitOfWork, _clock, NullLogger<RecurringJournalGenerator>.Instance);

    private async Task<Guid> TemplateAsync(bool autoPost = false, RecurrenceFrequency? frequency = RecurrenceFrequency.Monthly)
    {
        var result = await new CreateRecurringJournalCommandHandler(_fixture.DbContext, _fixture.UnitOfWork).Handle(
            new CreateRecurringJournalCommand(
                "RENT", "Office rent", null,
                [new RecurringJournalLineInput(_rentId, 1500m, 0m, "Rent"), new RecurringJournalLineInput(_bankId, 0m, 1500m)],
                frequency, 1, frequency is null ? null : new DateOnly(2026, 1, 5), AutoPost: autoPost),
            CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    [Fact]
    public async Task Update_RewritesTheLinesAndSchedule_ForLaterOccurrences()
    {
        var id = await TemplateAsync();

        var result = await new UpdateRecurringJournalCommandHandler(_fixture.DbContext, _fixture.UnitOfWork).Handle(
            new UpdateRecurringJournalCommand(
                id, "Office rent (new lease)", null,
                [new RecurringJournalLineInput(_rentId, 1800m, 0m, "Rent"), new RecurringJournalLineInput(_bankId, 0m, 1800m)],
                RecurrenceFrequency.Monthly, 1, new DateOnly(2026, 2, 5), AutoPost: true),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var template = await _fixture.DbContext.RecurringJournalTemplates.AsNoTracking().Include(t => t.Lines).FirstAsync(t => t.Id == id);
        Assert.Equal("Office rent (new lease)", template.Name);
        Assert.Equal(1800m, template.Lines.Sum(l => l.Debit));
        Assert.Equal(2, await _fixture.DbContext.RecurringJournalTemplateLines.CountAsync());
        Assert.Equal(new DateOnly(2026, 2, 5), template.NextRunDate);
        Assert.True(template.AutoPost);
    }

    [Fact]
    public async Task GenerateDue_CatchesUpEveryOccurrenceOnce()
    {
        var id = await TemplateAsync();

        var first = await Generator().GenerateDueAsync(CancellationToken.None);
        var second = await Generator().GenerateDueAsync(CancellationToken.None);

        Assert.Equal(3, first.Generated);
        Assert.Empty(first.Skipped);
        Assert.Equal(0, second.Generated);

        var entries = await _fixture.DbContext.JournalEntries.AsNoTracking().Include(e => e.Lines)
            .Where(e => e.SourceType == "RecurringJournal" && e.SourceId == id).OrderBy(e => e.EntryDate).ToListAsync();
        Assert.Equal([new DateOnly(2026, 1, 5), new DateOnly(2026, 2, 5), new DateOnly(2026, 3, 5)], entries.Select(e => e.EntryDate));
        Assert.All(entries, e => Assert.Equal(JournalEntryStatus.Draft, e.Status));
        Assert.All(entries, e => Assert.Equal(1500m, e.Lines.Sum(l => l.DebitAmount)));

        var template = await _fixture.DbContext.RecurringJournalTemplates.AsNoTracking().FirstAsync(t => t.Id == id);
        Assert.Equal(new DateOnly(2026, 4, 5), template.NextRunDate);
        Assert.Equal(3, await _fixture.DbContext.RecurringJournalRuns.CountAsync());
    }

    [Fact]
    public async Task AutoPost_PostsTheGeneratedEntries()
    {
        await TemplateAsync(autoPost: true);

        await Generator().GenerateDueAsync(CancellationToken.None);

        Assert.All(await _fixture.DbContext.JournalEntries.AsNoTracking().ToListAsync(), e => Assert.Equal(JournalEntryStatus.Posted, e.Status));
    }

    [Fact]
    public async Task ClosedPeriod_StopsTheTemplateAndRetriesLater()
    {
        var id = await TemplateAsync();
        var february = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.StartDate == new DateOnly(2026, 2, 1));
        february.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await Generator().GenerateDueAsync(CancellationToken.None);

        Assert.Equal(1, result.Generated);
        Assert.Single(result.Skipped);
        var template = await _fixture.DbContext.RecurringJournalTemplates.AsNoTracking().FirstAsync(t => t.Id == id);
        Assert.Equal(new DateOnly(2026, 2, 5), template.NextRunDate);
    }

    [Fact]
    public async Task PlainTemplate_IsNeverScheduledButDraftsOnDemand()
    {
        var id = await TemplateAsync(frequency: null);

        Assert.Equal(0, (await Generator().GenerateDueAsync(CancellationToken.None)).Generated);

        var drafted = await new CreateJournalFromTemplateCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _clock)
            .Handle(new CreateJournalFromTemplateCommand(id, new DateOnly(2026, 3, 1)), CancellationToken.None);

        Assert.True(drafted.IsSuccess, drafted.IsFailure ? drafted.FirstError.Message : null);
    }
}
