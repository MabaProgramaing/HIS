using GreenLand.Application.Features.Billing.PeriodClosing.Commands.CompleteChecklistItem;
using GreenLand.Application.Features.Billing.PeriodClosing.Commands.CreatePeriodClosingChecklist;
using GreenLand.Application.Features.Billing.PeriodClosing.Commands.ReopenChecklistItem;
using GreenLand.Application.Features.Billing.PeriodClosing.Queries.GetPeriodClosingChecklist;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.PeriodClosing;

/// <summary>Walks a real fiscal period's own month-end checklist (spec §116) from creation, through
/// checking off every task but the last, to the gate on Period Close itself -- the one piece of real
/// logic this feature has, since every other task is just a record that a person did something
/// elsewhere.</summary>
public class PeriodClosingChecklistLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _januaryId;

    public PeriodClosingChecklistLifecycleTests()
    {
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.SaveChanges();

        _januaryId = january.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreatePeriodClosingChecklistCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);
    private CompleteChecklistItemCommandHandler CompleteHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeCurrentUserService(), new FakeDateTimeProvider());
    private ReopenChecklistItemCommandHandler ReopenHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);
    private GetPeriodClosingChecklistQueryHandler GetHandler() => new(_fixture.DbContext);

    private static readonly PeriodClosingTaskType[] AllTasks =
    [
        PeriodClosingTaskType.BankReconciliation, PeriodClosingTaskType.ArReview, PeriodClosingTaskType.ApReview,
        PeriodClosingTaskType.InventoryValuation, PeriodClosingTaskType.InventoryReconciliation, PeriodClosingTaskType.Depreciation,
        PeriodClosingTaskType.Accruals, PeriodClosingTaskType.Prepayments, PeriodClosingTaskType.FxRevaluation,
        PeriodClosingTaskType.TaxReview, PeriodClosingTaskType.TrialBalanceReview, PeriodClosingTaskType.PeriodClose
    ];

    [Fact]
    public async Task Create_SeedsAllTwelveTasksUncompletedInSpecOrder()
    {
        var result = await CreateHandler().Handle(new CreatePeriodClosingChecklistCommand(_januaryId), CancellationToken.None);
        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var checklist = (await GetHandler().Handle(new GetPeriodClosingChecklistQuery(_januaryId), CancellationToken.None)).Value;

        Assert.Equal(12, checklist.Items.Count);
        Assert.False(checklist.IsFullyComplete);
        Assert.All(checklist.Items, i => Assert.False(i.IsCompleted));
        Assert.Equal(AllTasks, checklist.Items.OrderBy(i => i.SortOrder).Select(i => i.TaskType));
        Assert.Equal(PeriodClosingTaskType.PeriodClose, checklist.Items.MaxBy(i => i.SortOrder)!.TaskType);
    }

    [Fact]
    public async Task Create_SamePeriodTwice_SecondIsRejectedAsAlreadyExists()
    {
        await CreateHandler().Handle(new CreatePeriodClosingChecklistCommand(_januaryId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var duplicate = await CreateHandler().Handle(new CreatePeriodClosingChecklistCommand(_januaryId), CancellationToken.None);

        Assert.True(duplicate.IsFailure);
        Assert.Equal("PeriodClosingChecklist.AlreadyExists", duplicate.FirstError.Code);
    }

    [Fact]
    public async Task CompleteItem_PeriodCloseBeforeEverythingElseIsDone_IsRejected()
    {
        var checklistId = (await CreateHandler().Handle(new CreatePeriodClosingChecklistCommand(_januaryId), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CompleteHandler().Handle(new CompleteChecklistItemCommand(checklistId, PeriodClosingTaskType.PeriodClose, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PeriodClosingChecklist.InvalidTransition", result.FirstError.Code);
    }

    [Fact]
    public async Task FullLifecycle_CompleteElevenTasksThenPeriodClose_SucceedsAndReportsFullyComplete()
    {
        var checklistId = (await CreateHandler().Handle(new CreatePeriodClosingChecklistCommand(_januaryId), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        foreach (var task in AllTasks.Where(t => t != PeriodClosingTaskType.PeriodClose))
        {
            var result = await CompleteHandler().Handle(new CompleteChecklistItemCommand(checklistId, task, $"Verified {task}."), CancellationToken.None);
            Assert.True(result.IsSuccess, $"{task}: {result.FirstError.Message}");
            _fixture.DbContext.ChangeTracker.Clear();
        }

        // Every other task is done -- Period Close is now allowed.
        var closeResult = await CompleteHandler().Handle(new CompleteChecklistItemCommand(checklistId, PeriodClosingTaskType.PeriodClose, null), CancellationToken.None);
        Assert.True(closeResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var checklist = (await GetHandler().Handle(new GetPeriodClosingChecklistQuery(_januaryId), CancellationToken.None)).Value;
        Assert.True(checklist.IsFullyComplete);
        Assert.All(checklist.Items, i => Assert.True(i.IsCompleted));

        var bankRecItem = checklist.Items.Single(i => i.TaskType == PeriodClosingTaskType.BankReconciliation);
        Assert.Equal("Verified BankReconciliation.", bankRecItem.Notes);
        Assert.Equal("test-user", bankRecItem.CompletedBy);
        Assert.NotNull(bankRecItem.CompletedAt);
    }

    [Fact]
    public async Task CompleteItem_AlreadyCompleted_IsRejected()
    {
        var checklistId = (await CreateHandler().Handle(new CreatePeriodClosingChecklistCommand(_januaryId), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        await CompleteHandler().Handle(new CompleteChecklistItemCommand(checklistId, PeriodClosingTaskType.TaxReview, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var duplicate = await CompleteHandler().Handle(new CompleteChecklistItemCommand(checklistId, PeriodClosingTaskType.TaxReview, null), CancellationToken.None);

        Assert.True(duplicate.IsFailure);
        Assert.Equal("PeriodClosingChecklist.InvalidTransition", duplicate.FirstError.Code);
    }

    [Fact]
    public async Task ReopenItem_AnEarlierTaskWhilePeriodCloseIsChecked_IsRejectedUntilPeriodCloseReopensFirst()
    {
        var checklistId = (await CreateHandler().Handle(new CreatePeriodClosingChecklistCommand(_januaryId), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        foreach (var task in AllTasks)
        {
            await CompleteHandler().Handle(new CompleteChecklistItemCommand(checklistId, task, null), CancellationToken.None);
            _fixture.DbContext.ChangeTracker.Clear();
        }

        var reopenEarlier = await ReopenHandler().Handle(new ReopenChecklistItemCommand(checklistId, PeriodClosingTaskType.TaxReview), CancellationToken.None);
        Assert.True(reopenEarlier.IsFailure);
        Assert.Equal("PeriodClosingChecklist.InvalidTransition", reopenEarlier.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        var reopenClose = await ReopenHandler().Handle(new ReopenChecklistItemCommand(checklistId, PeriodClosingTaskType.PeriodClose), CancellationToken.None);
        Assert.True(reopenClose.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var reopenEarlierAgain = await ReopenHandler().Handle(new ReopenChecklistItemCommand(checklistId, PeriodClosingTaskType.TaxReview), CancellationToken.None);
        Assert.True(reopenEarlierAgain.IsSuccess);

        var checklist = (await GetHandler().Handle(new GetPeriodClosingChecklistQuery(_januaryId), CancellationToken.None)).Value;
        Assert.False(checklist.IsFullyComplete);
        Assert.False(checklist.Items.Single(i => i.TaskType == PeriodClosingTaskType.TaxReview).IsCompleted);
    }

    public void Dispose() => _fixture.Dispose();
}
