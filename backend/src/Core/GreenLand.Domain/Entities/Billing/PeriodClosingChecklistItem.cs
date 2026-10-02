using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One of the fixed twelve tasks on a <see cref="PeriodClosingChecklist"/>. Created only by
/// <see cref="PeriodClosingChecklist.CreateForPeriod"/> (never independently -- a task without a
/// checklist to belong to is meaningless), and completed/reopened only through the parent aggregate
/// so the "Period Close needs everything else done first" rule always has the full sibling list to
/// check against.</summary>
public sealed class PeriodClosingChecklistItem : AuditableEntity
{
    public Guid PeriodClosingChecklistId { get; private set; }

    public PeriodClosingTaskType TaskType { get; private set; }

    public int SortOrder { get; private set; }

    public bool IsCompleted { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public string? CompletedBy { get; private set; }

    public string? Notes { get; private set; }

    private PeriodClosingChecklistItem()
    {
    }

    internal static PeriodClosingChecklistItem Create(PeriodClosingTaskType taskType, int sortOrder) => new()
    {
        TaskType = taskType,
        SortOrder = sortOrder
    };

    internal void AssignToChecklist(Guid checklistId) => PeriodClosingChecklistId = checklistId;

    internal void Complete(string? completedBy, DateTimeOffset completedAt, string? notes)
    {
        if (IsCompleted)
            throw new InvalidOperationException($"'{TaskType}' is already complete.");

        IsCompleted = true;
        CompletedAt = completedAt;
        CompletedBy = completedBy;
        Notes = notes?.Trim();
    }

    internal void Reopen()
    {
        if (!IsCompleted)
            throw new InvalidOperationException($"'{TaskType}' is not yet complete.");

        IsCompleted = false;
        CompletedAt = null;
        CompletedBy = null;
    }
}
