using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One employee's review for one <see cref="PerformanceReviewCycle"/> (spec §65). Component scores are a
/// fixed 1.0-5.0 decimal scale (matching this build's "no generic rating-scale engine" rule) across the
/// cycle's own Goals/Competencies/Behavior/Attendance weighting (spec §66). <see cref="OverallScore"/> is
/// computed once, at <see cref="Submit"/>, from the cycle's weights snapshotted at that moment -- a later
/// edit to the cycle's weights never retroactively rewrites an already-submitted review, the same
/// snapshot-at-the-moment-of-action discipline <see cref="CompensationChangeRequest.CurrentSalary"/>
/// already applies.
/// </summary>
public sealed class PerformanceReview : AuditableEntity
{
    public const decimal MinScore = 1.0m;
    public const decimal MaxScore = 5.0m;

    public Guid EmployeeId { get; private set; }

    public Guid CycleId { get; private set; }

    public Guid ReviewerId { get; private set; }

    public PerformanceReviewType ReviewType { get; private set; }

    public DateOnly PeriodStart { get; private set; }

    public DateOnly PeriodEnd { get; private set; }

    public PerformanceReviewStatus Status { get; private set; }

    public decimal? GoalsScore { get; private set; }

    public decimal? CompetenciesScore { get; private set; }

    public decimal? BehaviorScore { get; private set; }

    public decimal? AttendanceScore { get; private set; }

    public decimal? OverallScore { get; private set; }

    public string? ManagerComments { get; private set; }

    public string? EmployeeComments { get; private set; }

    public DateTimeOffset? SubmittedAt { get; private set; }

    public DateTimeOffset? AcknowledgedAt { get; private set; }

    private PerformanceReview()
    {
    }

    public static PerformanceReview Create(
        Guid employeeId, Guid cycleId, Guid reviewerId, PerformanceReviewType reviewType, DateOnly periodStart, DateOnly periodEnd)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (cycleId == Guid.Empty)
            throw new ArgumentException("Cycle is required.", nameof(cycleId));

        if (reviewerId == Guid.Empty)
            throw new ArgumentException("Reviewer is required.", nameof(reviewerId));

        if (periodEnd < periodStart)
            throw new ArgumentException("Period end cannot be before the period start.", nameof(periodEnd));

        return new PerformanceReview
        {
            EmployeeId = employeeId,
            CycleId = cycleId,
            ReviewerId = reviewerId,
            ReviewType = reviewType,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            Status = PerformanceReviewStatus.Draft
        };
    }

    public void Start()
    {
        if (Status != PerformanceReviewStatus.Draft)
            throw new InvalidOperationException("Only a draft review can be started.");

        Status = PerformanceReviewStatus.InProgress;
    }

    public void RecordScores(decimal goalsScore, decimal competenciesScore, decimal behaviorScore, decimal attendanceScore, string? managerComments)
    {
        if (Status != PerformanceReviewStatus.InProgress)
            throw new InvalidOperationException("Only an in-progress review can have scores recorded.");

        ValidateScore(goalsScore, nameof(goalsScore));
        ValidateScore(competenciesScore, nameof(competenciesScore));
        ValidateScore(behaviorScore, nameof(behaviorScore));
        ValidateScore(attendanceScore, nameof(attendanceScore));

        GoalsScore = goalsScore;
        CompetenciesScore = competenciesScore;
        BehaviorScore = behaviorScore;
        AttendanceScore = attendanceScore;
        ManagerComments = string.IsNullOrWhiteSpace(managerComments) ? null : managerComments.Trim();
    }

    /// <summary>Computes and snapshots <see cref="OverallScore"/> from the cycle's own weights (spec §66) --
    /// the caller (handler) is responsible for loading the cycle and passing its four weights, since the
    /// review does not hold a live reference to it.</summary>
    public void Submit(decimal goalsWeight, decimal competenciesWeight, decimal behaviorWeight, decimal attendanceWeight, DateTimeOffset submittedAt)
    {
        if (Status != PerformanceReviewStatus.InProgress)
            throw new InvalidOperationException("Only an in-progress review can be submitted.");

        if (GoalsScore is null || CompetenciesScore is null || BehaviorScore is null || AttendanceScore is null)
            throw new InvalidOperationException("All four component scores must be recorded before submitting.");

        OverallScore = Math.Round(
            (GoalsScore.Value * goalsWeight
             + CompetenciesScore.Value * competenciesWeight
             + BehaviorScore.Value * behaviorWeight
             + AttendanceScore.Value * attendanceWeight) / 100m,
            2, MidpointRounding.AwayFromZero);

        Status = PerformanceReviewStatus.Submitted;
        SubmittedAt = submittedAt;
    }

    public void Acknowledge(string? employeeComments, DateTimeOffset acknowledgedAt)
    {
        if (Status != PerformanceReviewStatus.Submitted)
            throw new InvalidOperationException("Only a submitted review can be acknowledged.");

        EmployeeComments = string.IsNullOrWhiteSpace(employeeComments) ? null : employeeComments.Trim();
        AcknowledgedAt = acknowledgedAt;
        Status = PerformanceReviewStatus.Acknowledged;
    }

    private static void ValidateScore(decimal score, string paramName)
    {
        if (score < MinScore || score > MaxScore)
            throw new ArgumentException($"Score must be between {MinScore} and {MaxScore}.", paramName);
    }
}
