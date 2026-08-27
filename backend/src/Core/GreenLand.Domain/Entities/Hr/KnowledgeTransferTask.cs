using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One knowledge-transfer/handover task (spec §203) recorded against an <see cref="OffboardingCase"/> --
/// a real task list (successor, due date, outstanding-responsibility tracking), the same append-only
/// child-row shape <see cref="OffboardingClearance"/> already established, rather than the single
/// <see cref="OffboardingCase.KnowledgeTransferNotes"/> free-text blob that predates this.
/// </summary>
public sealed class KnowledgeTransferTask : AuditableEntity
{
    public Guid OffboardingCaseId { get; private set; }

    public string Description { get; private set; } = null!;

    /// <summary>The employee taking over this responsibility, when one has been identified.</summary>
    public Guid? SuccessorEmployeeId { get; private set; }

    public DateOnly DueDate { get; private set; }

    public KnowledgeTransferTaskStatus Status { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    private KnowledgeTransferTask()
    {
    }

    public static KnowledgeTransferTask Create(Guid offboardingCaseId, string description, Guid? successorEmployeeId, DateOnly dueDate)
    {
        if (offboardingCaseId == Guid.Empty)
            throw new ArgumentException("Offboarding case is required.", nameof(offboardingCaseId));

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Description is required.", nameof(description));

        return new KnowledgeTransferTask
        {
            OffboardingCaseId = offboardingCaseId,
            Description = description.Trim(),
            SuccessorEmployeeId = successorEmployeeId,
            DueDate = dueDate,
            Status = KnowledgeTransferTaskStatus.Pending
        };
    }

    public void Complete(DateTimeOffset completedAt)
    {
        if (Status != KnowledgeTransferTaskStatus.Pending)
            throw new InvalidOperationException("Only a pending knowledge transfer task can be completed.");

        Status = KnowledgeTransferTaskStatus.Completed;
        CompletedAt = completedAt;
    }
}
