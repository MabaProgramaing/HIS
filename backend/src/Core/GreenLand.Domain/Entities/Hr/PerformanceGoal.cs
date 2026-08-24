using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One goal/KPI (spec §67) at a Corporate/Department/Team/Individual <see cref="GoalLevel"/>.
/// <see cref="ProgressPercent"/>/<see cref="LatestEvidence"/> are the "as of now" projection folded from
/// the append-only <see cref="GoalProgressUpdate"/> ledger -- the same current-state-plus-ledger shape
/// <see cref="EmployeeCompetency"/> already established for <see cref="CompetencyAssessment"/>.
/// </summary>
public sealed class PerformanceGoal : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public Guid CycleId { get; private set; }

    public GoalLevel Level { get; private set; }

    public string Description { get; private set; } = null!;

    public string Measurement { get; private set; } = null!;

    public string Target { get; private set; } = null!;

    public string? Baseline { get; private set; }

    public decimal Weight { get; private set; }

    public DateOnly DueDate { get; private set; }

    public PerformanceGoalStatus Status { get; private set; }

    public decimal ProgressPercent { get; private set; }

    public string? LatestEvidence { get; private set; }

    public decimal? ManagerRating { get; private set; }

    public decimal? EmployeeRating { get; private set; }

    private PerformanceGoal()
    {
    }

    public static PerformanceGoal Create(
        Guid employeeId, Guid cycleId, GoalLevel level, string description, string measurement,
        string target, string? baseline, decimal weight, DateOnly dueDate)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (cycleId == Guid.Empty)
            throw new ArgumentException("Cycle is required.", nameof(cycleId));

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Goal description is required.", nameof(description));

        if (string.IsNullOrWhiteSpace(measurement))
            throw new ArgumentException("Measurement is required.", nameof(measurement));

        if (string.IsNullOrWhiteSpace(target))
            throw new ArgumentException("Target is required.", nameof(target));

        if (weight is <= 0 or > 100)
            throw new ArgumentException("Weight must be greater than 0 and no more than 100.", nameof(weight));

        return new PerformanceGoal
        {
            EmployeeId = employeeId,
            CycleId = cycleId,
            Level = level,
            Description = description.Trim(),
            Measurement = measurement.Trim(),
            Target = target.Trim(),
            Baseline = string.IsNullOrWhiteSpace(baseline) ? null : baseline.Trim(),
            Weight = weight,
            DueDate = dueDate,
            Status = PerformanceGoalStatus.Draft,
            ProgressPercent = 0
        };
    }

    public void Activate()
    {
        if (Status != PerformanceGoalStatus.Draft)
            throw new InvalidOperationException("Only a draft goal can be activated.");

        Status = PerformanceGoalStatus.Active;
    }

    /// <summary>Folds a new <see cref="GoalProgressUpdate"/> ledger entry into the goal's current-state
    /// fields -- called by the handler right after appending the ledger row.</summary>
    public void ApplyProgressUpdate(decimal progressPercent, string? evidence)
    {
        if (Status != PerformanceGoalStatus.Active)
            throw new InvalidOperationException("Only an active goal can have progress recorded.");

        if (progressPercent is < 0 or > 100)
            throw new ArgumentException("Progress must be between 0 and 100.", nameof(progressPercent));

        ProgressPercent = progressPercent;
        LatestEvidence = string.IsNullOrWhiteSpace(evidence) ? null : evidence.Trim();
    }

    public void Complete()
    {
        if (Status != PerformanceGoalStatus.Active)
            throw new InvalidOperationException("Only an active goal can be completed.");

        Status = PerformanceGoalStatus.Completed;
        ProgressPercent = 100;
    }

    public void Cancel()
    {
        if (Status is PerformanceGoalStatus.Completed or PerformanceGoalStatus.Cancelled)
            throw new InvalidOperationException("A completed or already-cancelled goal cannot be cancelled.");

        Status = PerformanceGoalStatus.Cancelled;
    }

    public void SetManagerRating(decimal rating)
    {
        if (rating is < PerformanceReview.MinScore or > PerformanceReview.MaxScore)
            throw new ArgumentException($"Rating must be between {PerformanceReview.MinScore} and {PerformanceReview.MaxScore}.", nameof(rating));

        ManagerRating = rating;
    }

    public void SetEmployeeRating(decimal rating)
    {
        if (rating is < PerformanceReview.MinScore or > PerformanceReview.MaxScore)
            throw new ArgumentException($"Rating must be between {PerformanceReview.MinScore} and {PerformanceReview.MaxScore}.", nameof(rating));

        EmployeeRating = rating;
    }
}
