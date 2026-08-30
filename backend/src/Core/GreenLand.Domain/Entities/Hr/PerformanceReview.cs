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

    public decimal? SelfGoalsScore { get; private set; }

    public decimal? SelfCompetenciesScore { get; private set; }

    public decimal? SelfBehaviorScore { get; private set; }

    public decimal? SelfAttendanceScore { get; private set; }

    public string? SelfAssessmentComments { get; private set; }

    public bool SelfAssessmentSkipped { get; private set; }

    public DateTimeOffset? SelfAssessmentSubmittedAt { get; private set; }

    public DateTimeOffset? CalibrationCompletedAt { get; private set; }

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

    /// <summary>Draft -> SelfReview (spec §19.1) -- the employee's own assessment window opens before the
    /// manager scores anything. A review type that doesn't use self-review skips straight past it via
    /// <see cref="SkipSelfAssessment"/> immediately after this, never by changing this transition's target.</summary>
    public void Start()
    {
        if (Status != PerformanceReviewStatus.Draft)
            throw new InvalidOperationException("Only a draft review can be started.");

        Status = PerformanceReviewStatus.SelfReview;
    }

    public void SubmitSelfAssessment(
        decimal selfGoalsScore, decimal selfCompetenciesScore, decimal selfBehaviorScore, decimal selfAttendanceScore,
        string? selfComments, DateTimeOffset submittedAt)
    {
        if (Status != PerformanceReviewStatus.SelfReview)
            throw new InvalidOperationException("Only a review awaiting self-review can have a self-assessment submitted.");

        ValidateScore(selfGoalsScore, nameof(selfGoalsScore));
        ValidateScore(selfCompetenciesScore, nameof(selfCompetenciesScore));
        ValidateScore(selfBehaviorScore, nameof(selfBehaviorScore));
        ValidateScore(selfAttendanceScore, nameof(selfAttendanceScore));

        SelfGoalsScore = selfGoalsScore;
        SelfCompetenciesScore = selfCompetenciesScore;
        SelfBehaviorScore = selfBehaviorScore;
        SelfAttendanceScore = selfAttendanceScore;
        SelfAssessmentComments = string.IsNullOrWhiteSpace(selfComments) ? null : selfComments.Trim();
        SelfAssessmentSkipped = false;
        SelfAssessmentSubmittedAt = submittedAt;
        Status = PerformanceReviewStatus.InProgress;
    }

    /// <summary>For a review type that doesn't use self-review (spec §19.1's "as applicable") -- moves
    /// straight to the manager's own scoring without recording any self-assessment fields, distinct from
    /// leaving them null because the stage was never reached.</summary>
    public void SkipSelfAssessment()
    {
        if (Status != PerformanceReviewStatus.SelfReview)
            throw new InvalidOperationException("Only a review awaiting self-review can skip it.");

        SelfAssessmentSkipped = true;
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

        Status = PerformanceReviewStatus.Calibration;
        SubmittedAt = submittedAt;
    }

    /// <summary>InProgress -> Calibration -> Submitted (spec §19.1) -- the calibration window itself is
    /// governed by the existing <see cref="CalibrationSession"/>/<see cref="CalibrationAdjustment"/>
    /// mechanism (which requires <see cref="OverallScore"/> to already be set, true from <see cref="Submit"/>
    /// onward); this method is the review-level gate a calibration session's closure calls to actually
    /// advance the review once its own adjustments (if any) are recorded.</summary>
    public void CompleteCalibration(DateTimeOffset completedAt)
    {
        if (Status != PerformanceReviewStatus.Calibration)
            throw new InvalidOperationException("Only a review awaiting calibration can have calibration completed.");

        CalibrationCompletedAt = completedAt;
        Status = PerformanceReviewStatus.Submitted;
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
