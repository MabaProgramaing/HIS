using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One calibrated adjustment to a manager's original <see cref="PerformanceReview.OverallScore"/> (spec
/// §68 -- "Maintain original and calibrated scores separately"). Append-only: this never overwrites the
/// review's own <see cref="PerformanceReview.OverallScore"/>, matching this build's immutability-of-history
/// convention already applied to <see cref="CalibrationAdjustment"/>'s siblings
/// (<see cref="CompetencyAssessment"/>, <see cref="GoalProgressUpdate"/>). Callers read a review's
/// "effective" score as the latest adjustment for it if one exists, falling back to
/// <see cref="PerformanceReview.OverallScore"/> otherwise -- computed at read time, never a second stored
/// column on the review itself.
/// </summary>
public sealed class CalibrationAdjustment : AuditableEntity
{
    public Guid SessionId { get; private set; }

    public Guid PerformanceReviewId { get; private set; }

    public decimal OriginalScore { get; private set; }

    public decimal AdjustedScore { get; private set; }

    public string Reason { get; private set; } = null!;

    public Guid AdjustedById { get; private set; }

    public DateTimeOffset AdjustedAt { get; private set; }

    private CalibrationAdjustment()
    {
    }

    public static CalibrationAdjustment Create(
        Guid sessionId, Guid performanceReviewId, decimal originalScore, decimal adjustedScore,
        string reason, Guid adjustedById, DateTimeOffset adjustedAt)
    {
        if (sessionId == Guid.Empty)
            throw new ArgumentException("Calibration session is required.", nameof(sessionId));

        if (performanceReviewId == Guid.Empty)
            throw new ArgumentException("Performance review is required.", nameof(performanceReviewId));

        if (adjustedScore < PerformanceReview.MinScore || adjustedScore > PerformanceReview.MaxScore)
        {
            throw new ArgumentException(
                $"Adjusted score must be between {PerformanceReview.MinScore} and {PerformanceReview.MaxScore}.", nameof(adjustedScore));
        }

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A calibration reason is required.", nameof(reason));

        if (adjustedById == Guid.Empty)
            throw new ArgumentException("Adjusted-by is required.", nameof(adjustedById));

        return new CalibrationAdjustment
        {
            SessionId = sessionId,
            PerformanceReviewId = performanceReviewId,
            OriginalScore = originalScore,
            AdjustedScore = adjustedScore,
            Reason = reason.Trim(),
            AdjustedById = adjustedById,
            AdjustedAt = adjustedAt
        };
    }
}
