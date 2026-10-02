using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>Tracks a fiscal period's own month-end close procedure (spec §116) -- one checklist per
/// period, seeded once with all twelve fixed tasks in their spec order. This aggregate performs none
/// of the underlying work itself (it doesn't run depreciation, revalue currency, or close the
/// period); it only records that a person did, and gates the final "Period Close" task behind every
/// other one already being checked, the same way a real closing procedure has a person go through
/// the list before they touch the "close" button.</summary>
public sealed class PeriodClosingChecklist : AuditableEntity
{
    private static readonly PeriodClosingTaskType[] AllTaskTypesInOrder =
    [
        PeriodClosingTaskType.BankReconciliation,
        PeriodClosingTaskType.ArReview,
        PeriodClosingTaskType.ApReview,
        PeriodClosingTaskType.InventoryValuation,
        PeriodClosingTaskType.InventoryReconciliation,
        PeriodClosingTaskType.Depreciation,
        PeriodClosingTaskType.Accruals,
        PeriodClosingTaskType.Prepayments,
        PeriodClosingTaskType.FxRevaluation,
        PeriodClosingTaskType.TaxReview,
        PeriodClosingTaskType.TrialBalanceReview,
        PeriodClosingTaskType.PeriodClose
    ];

    private readonly List<PeriodClosingChecklistItem> _items = [];

    public Guid FiscalPeriodId { get; private set; }

    public IReadOnlyList<PeriodClosingChecklistItem> Items => _items.AsReadOnly();

    public bool IsFullyComplete => _items.All(i => i.IsCompleted);

    private PeriodClosingChecklist()
    {
    }

    public static PeriodClosingChecklist CreateForPeriod(Guid fiscalPeriodId)
    {
        if (fiscalPeriodId == Guid.Empty)
            throw new ArgumentException("Fiscal period is required.", nameof(fiscalPeriodId));

        var checklist = new PeriodClosingChecklist { FiscalPeriodId = fiscalPeriodId };

        for (var i = 0; i < AllTaskTypesInOrder.Length; i++)
            checklist._items.Add(PeriodClosingChecklistItem.Create(AllTaskTypesInOrder[i], sortOrder: i + 1));

        return checklist;
    }

    /// <param name="completedBy">The acting user's username, for display -- the row's own
    /// <see cref="AuditableEntity.CreatedBy"/>/<see cref="AuditableEntity.UpdatedBy"/> already carry
    /// this from the save-changes interceptor, but a checklist item is a value inside the aggregate,
    /// not its own tracked entity for that interceptor's purposes, so it's captured explicitly here.</param>
    public void CompleteItem(PeriodClosingTaskType taskType, string? completedBy, DateTimeOffset completedAt, string? notes)
    {
        var item = _items.SingleOrDefault(i => i.TaskType == taskType)
            ?? throw new InvalidOperationException($"'{taskType}' is not a task on this checklist.");

        if (taskType == PeriodClosingTaskType.PeriodClose && _items.Any(i => i.TaskType != PeriodClosingTaskType.PeriodClose && !i.IsCompleted))
            throw new InvalidOperationException("Every other checklist item must be complete before Period Close can be checked off.");

        item.Complete(completedBy, completedAt, notes);
    }

    public void ReopenItem(PeriodClosingTaskType taskType)
    {
        var item = _items.SingleOrDefault(i => i.TaskType == taskType)
            ?? throw new InvalidOperationException($"'{taskType}' is not a task on this checklist.");

        // Reopening an earlier step while Period Close is already checked would leave a stale
        // "everything is done" claim standing on a task that no longer is -- so Period Close itself
        // must be reopened first.
        if (taskType != PeriodClosingTaskType.PeriodClose)
        {
            var periodClose = _items.Single(i => i.TaskType == PeriodClosingTaskType.PeriodClose);

            if (periodClose.IsCompleted)
                throw new InvalidOperationException("Reopen Period Close before reopening an earlier checklist item.");
        }

        item.Reopen();
    }
}
