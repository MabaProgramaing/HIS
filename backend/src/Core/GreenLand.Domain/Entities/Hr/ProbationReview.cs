using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One checkpoint review within a <see cref="ProbationRecord"/> (spec §20). A review may
/// optionally carry an <see cref="Outcome"/>, in which case it is also the decision that closes or
/// extends the probation -- checkpoint reviews with no outcome are just progress notes.</summary>
public sealed class ProbationReview : AuditableEntity
{
    public Guid RecordId { get; private set; }

    public ProbationReviewType ReviewType { get; private set; }

    public DateOnly ReviewDate { get; private set; }

    public Guid ReviewerId { get; private set; }

    public int? Rating { get; private set; }

    public string? Notes { get; private set; }

    public ProbationOutcome? Outcome { get; private set; }

    private ProbationReview()
    {
    }

    public static ProbationReview Create(
        Guid recordId, ProbationReviewType reviewType, DateOnly reviewDate, Guid reviewerId,
        int? rating, string? notes, ProbationOutcome? outcome)
    {
        if (recordId == Guid.Empty)
            throw new ArgumentException("Probation record is required.", nameof(recordId));

        if (reviewerId == Guid.Empty)
            throw new ArgumentException("Reviewer is required.", nameof(reviewerId));

        if (rating is < 1 or > 5)
            throw new ArgumentException("Rating must be between 1 and 5.", nameof(rating));

        return new ProbationReview
        {
            RecordId = recordId,
            ReviewType = reviewType,
            ReviewDate = reviewDate,
            ReviewerId = reviewerId,
            Rating = rating,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Outcome = outcome
        };
    }
}
