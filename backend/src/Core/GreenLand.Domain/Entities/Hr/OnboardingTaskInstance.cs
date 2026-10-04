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

    /// <summary>
    /// Marks the task done. <b>Evidence the template demanded has to be supplied (HIS-235):</b>
    /// <see cref="RequiredEvidence"/> describes what has to be produced -- a signed policy, a copy of a
    /// licence -- and nothing checked it, so the field was documentation rather than a rule.
    /// </summary>
    public void Complete(string completedBy, DateTimeOffset completedAt, string? evidenceNote)
    {
        if (Status is not (OnboardingTaskStatus.Pending or OnboardingTaskStatus.InProgress))
            throw new InvalidOperationException("Only a pending or in-progress task can be completed.");

        if (string.IsNullOrWhiteSpace(completedBy))
            throw new ArgumentException("Completed-by is required.", nameof(completedBy));

        // A task that names the evidence it needs and is closed without any is the same quiet bypass as a
        // skipped mandatory task, one step further along.
        if (!string.IsNullOrWhiteSpace(RequiredEvidence) && string.IsNullOrWhiteSpace(evidenceNote))
            throw new ArgumentException($"This task requires evidence ({RequiredEvidence}).", nameof(evidenceNote));

        Status = OnboardingTaskStatus.Completed;
        CompletedAt = completedAt;
        CompletedBy = completedBy.Trim();
        EvidenceNote = string.IsNullOrWhiteSpace(evidenceNote) ? null : evidenceNote.Trim();
    }

    /// <summary>
    /// Skips the task. <b>A mandatory task may be skipped and has to say why (HIS-235).</b>
    ///
    /// <para>
    /// Ported from <c>PreparationSafetyCheck</c>, which states the same hazard one module over:
    /// <i>"Not applicable on a mandatory containment control is how a control gets skipped quietly; it has
    /// to say why."</i> Forbidding the skip outright would be wrong -- an internal transfer genuinely does
    /// not need a new ID badge, which is why <c>Skip</c> exists -- so the rule is a reason, not a refusal.
    /// </para>
    ///
    /// <para>
    /// <b>Why the completion stamps are reused, decided rather than inherited.</b> This writes
    /// <see cref="CompletedAt"/>, <see cref="CompletedBy"/> and <see cref="EvidenceNote"/>, so a skipped
    /// task carries completion fields and the evidence field holds the reason it was <i>not</i> completed.
    /// That is kept: one timeline pair for "when this task stopped being open, and who closed it" is more
    /// useful than two nullable pairs a reader has to combine, and <see cref="Status"/> travels beside them
    /// in <c>OnboardingTaskInstanceDto</c>, so nothing can mistake a skip for a completion. The naming is
    /// the cost; splitting the fields would be a migration and is banked rather than smuggled in here.
    /// </para>
    /// </summary>
    public void Skip(string skippedBy, DateTimeOffset skippedAt, string? reason)
    {
        if (Status is not (OnboardingTaskStatus.Pending or OnboardingTaskStatus.InProgress))
            throw new InvalidOperationException("Only a pending or in-progress task can be skipped.");

        if (IsMandatory && string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Skipping a mandatory onboarding task requires a reason.", nameof(reason));

        Status = OnboardingTaskStatus.Skipped;
        CompletedAt = skippedAt;
        CompletedBy = skippedBy.Trim();
        EvidenceNote = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }
}
