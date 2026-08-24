using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One snapshotted checklist item within an <see cref="OnboardingInstance"/> (spec §18).</summary>
public sealed class OnboardingTaskInstance : AuditableEntity
{
    public Guid InstanceId { get; private set; }

    public string TaskName { get; private set; } = null!;

    public string? Description { get; private set; }

    public string OwnerRole { get; private set; } = null!;

    public DateOnly DueDate { get; private set; }

    public bool IsMandatory { get; private set; }

    public string? RequiredEvidence { get; private set; }

    public int Sequence { get; private set; }

    public OnboardingTaskStatus Status { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public string? CompletedBy { get; private set; }

    public string? EvidenceNote { get; private set; }

    private OnboardingTaskInstance()
    {
    }

    public static OnboardingTaskInstance Create(
        Guid instanceId, string taskName, string? description, string ownerRole,
        DateOnly dueDate, bool isMandatory, string? requiredEvidence, int sequence)
    {
        if (instanceId == Guid.Empty)
            throw new ArgumentException("Onboarding instance is required.", nameof(instanceId));

        if (string.IsNullOrWhiteSpace(taskName))
            throw new ArgumentException("Task name is required.", nameof(taskName));

        return new OnboardingTaskInstance
        {
            InstanceId = instanceId,
            TaskName = taskName.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            OwnerRole = ownerRole.Trim(),
            DueDate = dueDate,
            IsMandatory = isMandatory,
            RequiredEvidence = string.IsNullOrWhiteSpace(requiredEvidence) ? null : requiredEvidence.Trim(),
            Sequence = sequence,
            Status = OnboardingTaskStatus.Pending
        };
    }

    public void Complete(string completedBy, DateTimeOffset completedAt, string? evidenceNote)
    {
        if (Status is not (OnboardingTaskStatus.Pending or OnboardingTaskStatus.InProgress))
            throw new InvalidOperationException("Only a pending or in-progress task can be completed.");

        if (string.IsNullOrWhiteSpace(completedBy))
            throw new ArgumentException("Completed-by is required.", nameof(completedBy));

        Status = OnboardingTaskStatus.Completed;
        CompletedAt = completedAt;
        CompletedBy = completedBy.Trim();
        EvidenceNote = string.IsNullOrWhiteSpace(evidenceNote) ? null : evidenceNote.Trim();
    }

    public void Skip(string skippedBy, DateTimeOffset skippedAt, string? reason)
    {
        if (Status is not (OnboardingTaskStatus.Pending or OnboardingTaskStatus.InProgress))
            throw new InvalidOperationException("Only a pending or in-progress task can be skipped.");

        Status = OnboardingTaskStatus.Skipped;
        CompletedAt = skippedAt;
        CompletedBy = skippedBy.Trim();
        EvidenceNote = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }
}
