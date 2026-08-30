namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// Spec §19.1: "Draft, self-review, manager review, calibration, acknowledgement and completed states as
/// applicable." <see cref="SelfReview"/> and <see cref="Calibration"/> are appended after the four original
/// members (declaration order is harmless here since <c>PerformanceReviewConfiguration</c> persists this
/// enum via <c>HasConversion&lt;string&gt;()</c>, by name not ordinal) purely to keep the diff minimal. The
/// real lifecycle order is Draft -> SelfReview -> InProgress (manager review) -> Calibration -> Submitted
/// (calibration-complete, awaiting acknowledgement) -> Acknowledged -- governed entirely by
/// <see cref="PerformanceReview"/>'s own transition methods, not by declaration order.
/// </summary>
public enum PerformanceReviewStatus
{
    Draft,
    InProgress,
    Submitted,
    Acknowledged,
    SelfReview,
    Calibration
}
