using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A named review period (spec §65, e.g. "2026 Annual Review") that every <see cref="PerformanceReview"/>
/// belongs to. Carries the Performance Framework's configurable component weighting (spec §66 -- "Allow
/// configurable weighting... Do not hardcode percentages") as four fixed decimal fields that must sum to
/// 100, rather than a generic rule/formula engine: <see cref="PerformanceReview.Submit"/> reads these four
/// weights to compute its own <see cref="PerformanceReview.OverallScore"/>, so changing a cycle's weights
/// only affects reviews submitted under it, never retroactively rewrites an already-submitted review's
/// snapshotted score.
/// </summary>
public sealed class PerformanceReviewCycle : AuditableEntity
{
    public string Name { get; private set; } = null!;

    public DateOnly StartDate { get; private set; }

    public DateOnly EndDate { get; private set; }

    public PerformanceReviewCycleStatus Status { get; private set; }

    public decimal GoalsWeight { get; private set; }

    public decimal CompetenciesWeight { get; private set; }

    public decimal BehaviorWeight { get; private set; }

    public decimal AttendanceWeight { get; private set; }

    private PerformanceReviewCycle()
    {
    }

    public static PerformanceReviewCycle Create(
        string name,
        DateOnly startDate,
        DateOnly endDate,
        decimal goalsWeight,
        decimal competenciesWeight,
        decimal behaviorWeight,
        decimal attendanceWeight)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Cycle name is required.", nameof(name));

        if (endDate < startDate)
            throw new ArgumentException("End date cannot be before the start date.", nameof(endDate));

        ValidateWeights(goalsWeight, competenciesWeight, behaviorWeight, attendanceWeight);

        return new PerformanceReviewCycle
        {
            Name = name.Trim(),
            StartDate = startDate,
            EndDate = endDate,
            Status = PerformanceReviewCycleStatus.Draft,
            GoalsWeight = goalsWeight,
            CompetenciesWeight = competenciesWeight,
            BehaviorWeight = behaviorWeight,
            AttendanceWeight = attendanceWeight
        };
    }

    public void UpdateWeights(decimal goalsWeight, decimal competenciesWeight, decimal behaviorWeight, decimal attendanceWeight)
    {
        if (Status != PerformanceReviewCycleStatus.Draft)
            throw new InvalidOperationException("Only a draft cycle's weights can be edited.");

        ValidateWeights(goalsWeight, competenciesWeight, behaviorWeight, attendanceWeight);

        GoalsWeight = goalsWeight;
        CompetenciesWeight = competenciesWeight;
        BehaviorWeight = behaviorWeight;
        AttendanceWeight = attendanceWeight;
    }

    public void Activate()
    {
        if (Status != PerformanceReviewCycleStatus.Draft)
            throw new InvalidOperationException("Only a draft cycle can be activated.");

        Status = PerformanceReviewCycleStatus.Active;
    }

    public void Close()
    {
        if (Status != PerformanceReviewCycleStatus.Active)
            throw new InvalidOperationException("Only an active cycle can be closed.");

        Status = PerformanceReviewCycleStatus.Closed;
    }

    private static void ValidateWeights(decimal goalsWeight, decimal competenciesWeight, decimal behaviorWeight, decimal attendanceWeight)
    {
        if (goalsWeight < 0 || competenciesWeight < 0 || behaviorWeight < 0 || attendanceWeight < 0)
            throw new ArgumentException("Component weights cannot be negative.");

        if (goalsWeight + competenciesWeight + behaviorWeight + attendanceWeight != 100m)
            throw new ArgumentException("Component weights must add up to exactly 100.");
    }
}
