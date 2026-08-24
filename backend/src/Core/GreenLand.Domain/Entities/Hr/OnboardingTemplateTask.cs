using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One checklist item belonging to an <see cref="OnboardingTemplate"/> (spec §18).</summary>
public sealed class OnboardingTemplateTask : AuditableEntity
{
    public Guid TemplateId { get; private set; }

    public string TaskName { get; private set; } = null!;

    public string? Description { get; private set; }

    public string OwnerRole { get; private set; } = null!;

    public int DueDaysFromStart { get; private set; }

    public bool IsMandatory { get; private set; }

    public string? RequiredEvidence { get; private set; }

    public int Sequence { get; private set; }

    private OnboardingTemplateTask()
    {
    }

    public static OnboardingTemplateTask Create(
        Guid templateId, string taskName, string? description, string ownerRole,
        int dueDaysFromStart, bool isMandatory, string? requiredEvidence, int sequence)
    {
        if (templateId == Guid.Empty)
            throw new ArgumentException("Template is required.", nameof(templateId));

        if (string.IsNullOrWhiteSpace(taskName))
            throw new ArgumentException("Task name is required.", nameof(taskName));

        if (string.IsNullOrWhiteSpace(ownerRole))
            throw new ArgumentException("Owner role is required.", nameof(ownerRole));

        return new OnboardingTemplateTask
        {
            TemplateId = templateId,
            TaskName = taskName.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            OwnerRole = ownerRole.Trim(),
            DueDaysFromStart = dueDaysFromStart,
            IsMandatory = isMandatory,
            RequiredEvidence = string.IsNullOrWhiteSpace(requiredEvidence) ? null : requiredEvidence.Trim(),
            Sequence = sequence
        };
    }
}
