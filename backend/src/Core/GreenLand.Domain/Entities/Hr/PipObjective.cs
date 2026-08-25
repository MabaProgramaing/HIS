using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One concrete goal within a <see cref="PerformanceImprovementPlan"/> (spec §69's "Goals").</summary>
public sealed class PipObjective : AuditableEntity
{
    public Guid PlanId { get; private set; }

    public string Description { get; private set; } = null!;

    public DateOnly TargetDate { get; private set; }

    public PipObjectiveStatus Status { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    private PipObjective()
    {
    }

    public static PipObjective Create(Guid planId, string description, DateOnly targetDate)
    {
        if (planId == Guid.Empty)
            throw new ArgumentException("Plan is required.", nameof(planId));

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Objective description is required.", nameof(description));

        return new PipObjective
        {
            PlanId = planId,
            Description = description.Trim(),
            TargetDate = targetDate,
            Status = PipObjectiveStatus.Open
        };
    }

    public void Complete(DateTimeOffset completedAt)
    {
        if (Status != PipObjectiveStatus.Open)
            throw new InvalidOperationException("This objective is already completed.");

        Status = PipObjectiveStatus.Completed;
        CompletedAt = completedAt;
    }
}
