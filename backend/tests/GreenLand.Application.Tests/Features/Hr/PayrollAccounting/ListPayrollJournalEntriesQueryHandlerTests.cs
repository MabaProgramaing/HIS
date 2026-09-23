using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollAccounting.DTOs;
using GreenLand.Application.Features.Hr.PayrollAccounting.Queries.ListPayrollJournalEntries;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.PayrollAccounting;

/// <summary>
/// First coverage for this handler, added alongside removing its N+1: it read every entry's lines in
/// its own round trip, once per entry, on a list that takes no page size. The totals are what that loop
/// existed to produce, so they are what these tests pin -- including the two cases a grouped read gets
/// wrong if written carelessly: an entry with no lines at all, and entries whose lines must not bleed
/// into each other's totals.
///
/// One journal entry per payroll run is a unique constraint, so each entry below needs its own run --
/// which is also what bounds the N: one per payroll run ever posted, unpaged.
/// </summary>
public class ListPayrollJournalEntriesQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private int _sequence;

    private PayrollRun SeedRun()
    {
        _sequence++;
        var run = PayrollRun.Create(
            $"PR-{_sequence:000}", null, PayrollRunType.Regular,
            new DateOnly(2026, 1, 1).AddMonths(_sequence), new DateOnly(2026, 1, 28).AddMonths(_sequence), null);

        _fixture.DbContext.PayrollRuns.Add(run);
        _fixture.DbContext.SaveChanges();
        return run;
    }

    private PayrollJournalEntry Seed(PayrollRun run, string batch, params (decimal Debit, decimal Credit)[] lines)
    {
        var entry = PayrollJournalEntry.Create(run.Id, batch, $"checksum-{batch}", DateTimeOffset.UtcNow);
        _fixture.DbContext.PayrollJournalEntries.Add(entry);
        _fixture.DbContext.SaveChanges();

        foreach (var (debit, credit) in lines)
        {
            _fixture.DbContext.PayrollJournalLines.Add(
                PayrollJournalLine.Create(entry.Id, "5100", "Salaries", debit, credit, null, null));
        }

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return entry;
    }

    private Task<Result<List<PayrollJournalEntryDto>>> ListAsync(Guid? runId) =>
        new ListPayrollJournalEntriesQueryHandler(_fixture.DbContext)
            .Handle(new ListPayrollJournalEntriesQuery(runId), CancellationToken.None);

    [Fact]
    public async Task Totals_are_summed_per_entry_and_do_not_bleed_between_entries()
    {
        Seed(SeedRun(), "B-001", (100m, 0m), (250m, 0m), (0m, 350m));
        Seed(SeedRun(), "B-002", (40m, 0m), (0m, 40m));

        var result = await ListAsync(null);

        Assert.True(result.IsSuccess);
        var first = result.Value.Single(e => e.BatchNumber == "B-001");
        var second = result.Value.Single(e => e.BatchNumber == "B-002");

        Assert.Equal(350m, first.TotalDebits);
        Assert.Equal(350m, first.TotalCredits);
        Assert.Equal(40m, second.TotalDebits);
        Assert.Equal(40m, second.TotalCredits);
    }

    [Fact]
    public async Task An_entry_with_no_lines_reports_zero_rather_than_being_dropped()
    {
        var run = SeedRun();
        Seed(run, "B-EMPTY");

        var entry = Assert.Single((await ListAsync(run.Id)).Value);

        Assert.Equal("B-EMPTY", entry.BatchNumber);
        Assert.Equal(0m, entry.TotalDebits);
        Assert.Equal(0m, entry.TotalCredits);
    }

    [Fact]
    public async Task Filtering_by_run_excludes_another_runs_entry_and_its_lines()
    {
        var mineRun = SeedRun();
        Seed(mineRun, "B-MINE", (10m, 0m));
        Seed(SeedRun(), "B-THEIRS", (999m, 0m));

        var mine = (await ListAsync(mineRun.Id)).Value;

        var only = Assert.Single(mine);
        Assert.Equal("B-MINE", only.BatchNumber);
        Assert.Equal(10m, only.TotalDebits);
        Assert.Equal(mineRun.PayrollRunNumber, only.PayrollRunNumber);
    }

    [Fact]
    public async Task Without_a_run_filter_every_entry_comes_back_newest_first()
    {
        Seed(SeedRun(), "B-001", (10m, 0m));
        Seed(SeedRun(), "B-002", (20m, 0m));

        var all = (await ListAsync(null)).Value;

        Assert.Equal(2, all.Count);
        Assert.Equal("B-002", all[0].BatchNumber);
    }

    public void Dispose() => _fixture.Dispose();
}
