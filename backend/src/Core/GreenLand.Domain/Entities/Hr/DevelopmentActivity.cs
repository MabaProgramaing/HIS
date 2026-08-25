using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One development action within a <see cref="CareerDevelopmentPlan"/> (spec §74) -- optionally
/// linked to a <see cref="TrainingCourse"/> from the catalog, or free text when it isn't a formal course
/// (e.g. a stretch assignment, mentoring).</summary>
public sealed class DevelopmentActivity : AuditableEntity
{
    public Guid PlanId { get; private set; }

    public string Description { get; private set; } = null!;

    public Guid? TrainingCourseId { get; private set; }

    public DateOnly TargetDate { get; private set; }

    public DevelopmentActivityStatus Status { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    private DevelopmentActivity()
    {
    }

    public static DevelopmentActivity Create(Guid planId, string description, DateOnly targetDate, Guid? trainingCourseId = null)
    {
        if (planId == Guid.Empty)
            throw new ArgumentException("Plan is required.", nameof(planId));

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Activity description is required.", nameof(description));

        return new DevelopmentActivity
        {
            PlanId = planId,
            Description = description.Trim(),
            TrainingCourseId = trainingCourseId,
            TargetDate = targetDate,
            Status = DevelopmentActivityStatus.Planned
        };
    }

    public void Start()
    {
        if (Status != DevelopmentActivityStatus.Planned)
            throw new InvalidOperationException("Only a planned activity can be started.");

        Status = DevelopmentActivityStatus.InProgress;
    }

    public void Complete(DateTimeOffset completedAt)
    {
        if (Status is not (DevelopmentActivityStatus.Planned or DevelopmentActivityStatus.InProgress))
            throw new InvalidOperationException("Only a planned or in-progress activity can be completed.");

        Status = DevelopmentActivityStatus.Completed;
        CompletedAt = completedAt;
    }
}
