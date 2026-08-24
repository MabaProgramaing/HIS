using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One employee's run through an <see cref="OnboardingTemplate"/>. The template's tasks are snapshotted
/// into <see cref="OnboardingTaskInstance"/> rows when this is created, so later edits to the template
/// never retroactively change a checklist already in progress (spec §18).
/// </summary>
public sealed class OnboardingInstance : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public Guid TemplateId { get; private set; }

    public DateOnly StartedOn { get; private set; }

    public OnboardingInstanceStatus Status { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    private OnboardingInstance()
    {
    }

    public static OnboardingInstance Create(Guid employeeId, Guid templateId, DateOnly startedOn)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (templateId == Guid.Empty)
            throw new ArgumentException("Template is required.", nameof(templateId));

        return new OnboardingInstance
        {
            EmployeeId = employeeId,
            TemplateId = templateId,
            StartedOn = startedOn,
            Status = OnboardingInstanceStatus.InProgress
        };
    }

    public void Complete(DateTimeOffset completedAt)
    {
        if (Status != OnboardingInstanceStatus.InProgress)
            throw new InvalidOperationException("Only an in-progress onboarding can be completed.");

        Status = OnboardingInstanceStatus.Completed;
        CompletedAt = completedAt;
    }

    public void Cancel()
    {
        if (Status != OnboardingInstanceStatus.InProgress)
            throw new InvalidOperationException("Only an in-progress onboarding can be cancelled.");

        Status = OnboardingInstanceStatus.Cancelled;
    }
}
