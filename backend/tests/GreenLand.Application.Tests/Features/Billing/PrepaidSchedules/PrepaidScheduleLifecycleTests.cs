using GreenLand.Application.Features.Billing.PrepaidSchedules.Commands.CreatePrepaidSchedule;
using GreenLand.Application.Features.Billing.PrepaidSchedules.Commands.RecognizePrepaidScheduleLine;
using GreenLand.Application.Features.Billing.PrepaidSchedules.Queries.GetPrepaidSchedule;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.PrepaidSchedules;

/// <summary>Walks a prepaid schedule's full lifecycle (Create with lines -> Recognize each line)
/// through the real command handlers, checking the real posted GL impact per recognized period --
/// the same "prove it for real" bar this session's other posting-timing-sensitive slices set.</summary>
public class PrepaidScheduleLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _januaryId;
    private readonly Guid _februaryId;
    private readonly Guid _prepaidAssetId;
    private readonly Guid _insuranceExpenseId;
    private readonly Guid _deferredRevenueId;
    private readonly Guid _serviceRevenueId;

    public PrepaidScheduleLifecycleTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var february = FiscalPeriod.Create(fiscalYear.Id, "February", new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 28));
        var prepaidAsset = Account.Create("1400", "Prepaid Insurance", AccountType.Asset, isPostingAccount: true);
        var insuranceExpense = Account.Create("5100", "Insurance Expense", AccountType.Expense, isPostingAccount: true);
        var deferredRevenue = Account.Create("2300", "Deferred Revenue", AccountType.Liability, isPostingAccount: true);
        var serviceRevenue = Account.Create("4100", "Service Revenue", AccountType.Revenue, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.AddRange(january, february);
        _fixture.DbContext.Accounts.AddRange(prepaidAsset, insuranceExpense, deferredRevenue, serviceRevenue);
        _fixture.DbContext.SaveChanges();

        _januaryId = january.Id;
        _februaryId = february.Id;
        _prepaidAssetId = prepaidAsset.Id;
        _insuranceExpenseId = insuranceExpense.Id;
        _deferredRevenueId = deferredRevenue.Id;
        _serviceRevenueId = serviceRevenue.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreatePrepaidScheduleCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private RecognizePrepaidScheduleLineCommandHandler RecognizeHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private GetPrepaidScheduleQueryHandler GetHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Create_PrepaidExpenseSchedule_CreatesScheduleWithLinesAndDerivedTotal()
    {
        var command = new CreatePrepaidScheduleCommand(
            PrepaidScheduleType.PrepaidExpense, _prepaidAssetId, _insuranceExpenseId, "Annual insurance policy",
            [new CreatePrepaidScheduleLineInput(_januaryId, 1000m), new CreatePrepaidScheduleLineInput(_februaryId, 1000m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var schedule = await _fixture.DbContext.PrepaidSchedules.Include(s => s.Lines).FirstAsync(s => s.Id == result.Value);
        Assert.Equal(2, schedule.Lines.Count);
        Assert.Equal(2000m, schedule.TotalAmount);
        Assert.All(schedule.Lines, l => Assert.False(l.Recognized));
    }

    [Fact]
    public async Task Create_NonExistentFiscalPeriod_Fails()
    {
        var command = new CreatePrepaidScheduleCommand(
            PrepaidScheduleType.PrepaidExpense, _prepaidAssetId, _insuranceExpenseId, null, [new CreatePrepaidScheduleLineInput(Guid.NewGuid(), 1000m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PrepaidSchedule.InvalidPeriod", result.FirstError.Code);
    }

    [Fact]
    public async Task RecognizeLine_PrepaidExpenseLine_PostsJournalEntryDebitingExpenseCreditingPrepaidAsset()
    {
        var created = await CreateHandler().Handle(
            new CreatePrepaidScheduleCommand(
                PrepaidScheduleType.PrepaidExpense, _prepaidAssetId, _insuranceExpenseId, null, [new CreatePrepaidScheduleLineInput(_januaryId, 1000m)]),
            CancellationToken.None);
        var schedule = await _fixture.DbContext.PrepaidSchedules.Include(s => s.Lines).FirstAsync(s => s.Id == created.Value);
        var lineId = schedule.Lines.Single().Id;
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await RecognizeHandler().Handle(new RecognizePrepaidScheduleLineCommand(created.Value, lineId, new DateOnly(2026, 1, 31)), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var journalEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == result.Value);
        Assert.Equal(JournalEntryStatus.Posted, journalEntry.Status);
        var expenseLine = journalEntry.Lines.Single(l => l.AccountId == _insuranceExpenseId);
        var assetLine = journalEntry.Lines.Single(l => l.AccountId == _prepaidAssetId);
        Assert.Equal(1000m, expenseLine.DebitAmount);
        Assert.Equal(1000m, assetLine.CreditAmount);

        var updatedSchedule = await GetHandler().Handle(new GetPrepaidScheduleQuery(created.Value), CancellationToken.None);
        var updatedLine = updatedSchedule.Value.Lines.Single();
        Assert.True(updatedLine.Recognized);
        Assert.Equal(result.Value, updatedLine.JournalEntryId);
    }

    [Fact]
    public async Task RecognizeLine_DeferredRevenueLine_PostsJournalEntryDebitingDeferredRevenueCreditingRevenue()
    {
        var created = await CreateHandler().Handle(
            new CreatePrepaidScheduleCommand(
                PrepaidScheduleType.DeferredRevenue, _deferredRevenueId, _serviceRevenueId, null, [new CreatePrepaidScheduleLineInput(_januaryId, 500m)]),
            CancellationToken.None);
        var schedule = await _fixture.DbContext.PrepaidSchedules.Include(s => s.Lines).FirstAsync(s => s.Id == created.Value);
        var lineId = schedule.Lines.Single().Id;
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await RecognizeHandler().Handle(new RecognizePrepaidScheduleLineCommand(created.Value, lineId, new DateOnly(2026, 1, 31)), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var journalEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == result.Value);
        var deferredLine = journalEntry.Lines.Single(l => l.AccountId == _deferredRevenueId);
        var revenueLine = journalEntry.Lines.Single(l => l.AccountId == _serviceRevenueId);
        Assert.Equal(500m, deferredLine.DebitAmount);
        Assert.Equal(500m, revenueLine.CreditAmount);
    }

    [Fact]
    public async Task RecognizeLine_AlreadyRecognizedLine_Fails()
    {
        var created = await CreateHandler().Handle(
            new CreatePrepaidScheduleCommand(
                PrepaidScheduleType.PrepaidExpense, _prepaidAssetId, _insuranceExpenseId, null, [new CreatePrepaidScheduleLineInput(_januaryId, 1000m)]),
            CancellationToken.None);
        var schedule = await _fixture.DbContext.PrepaidSchedules.Include(s => s.Lines).FirstAsync(s => s.Id == created.Value);
        var lineId = schedule.Lines.Single().Id;
        await RecognizeHandler().Handle(new RecognizePrepaidScheduleLineCommand(created.Value, lineId, new DateOnly(2026, 1, 31)), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await RecognizeHandler().Handle(new RecognizePrepaidScheduleLineCommand(created.Value, lineId, new DateOnly(2026, 1, 31)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PrepaidSchedule.AlreadyRecognized", result.FirstError.Code);
    }

    [Fact]
    public async Task RecognizeLine_UnknownLineId_Fails()
    {
        var created = await CreateHandler().Handle(
            new CreatePrepaidScheduleCommand(
                PrepaidScheduleType.PrepaidExpense, _prepaidAssetId, _insuranceExpenseId, null, [new CreatePrepaidScheduleLineInput(_januaryId, 1000m)]),
            CancellationToken.None);

        var result = await RecognizeHandler().Handle(new RecognizePrepaidScheduleLineCommand(created.Value, Guid.NewGuid(), new DateOnly(2026, 1, 31)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PrepaidSchedule.LineNotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
