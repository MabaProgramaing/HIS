using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>What the review concluded about one break-glass access (spec §47; HIS-099).</summary>
public enum BreakGlassReviewOutcome
{
    /// <summary>There was a reason, and it was a good one.</summary>
    Appropriate = 1,

    /// <summary>There was not. This is the outcome the whole mechanism exists to surface.</summary>
    Inappropriate = 2,

    /// <summary>The reviewer needs to ask somebody before deciding.</summary>
    NeedsFollowUp = 3,
}

/// <summary>
/// A pharmacist opening a patient's medication profile they have no working relationship with
/// (spec §47; HIS-099).
///
/// Break-glass is not a permission — everybody who can read a profile can open one. It is the record
/// that the reading happened, why, and that somebody looked at the reason afterwards. Three things
/// make it work and all three are easy to leave out:
/// <list type="bullet">
/// <item>a <em>reason</em>, typed at the moment, not chosen from a list that makes "other" the default;</item>
/// <item>a <em>time box</em>, so the access does not become a standing permission nobody revokes; and</item>
/// <item>a <em>review</em>, because an access log nobody reads is a log that permits everything.</item>
/// </list>
/// </summary>
public sealed class PharmacyBreakGlassAccess : AuditableEntity
{
    public Guid AppUserId { get; private set; }

    public Guid PatientId { get; private set; }

    /// <summary>Why, in the pharmacist's own words. Required, and not a picklist.</summary>
    public string Reason { get; private set; } = null!;

    /// <summary>The coded reason beside the words, where the hospital keeps a list.</summary>
    public Guid? ReasonItemId { get; private set; }

    public DateTimeOffset OpenedAt { get; private set; }

    /// <summary>When it stops working. A break-glass that does not expire is a permission.</summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public Guid? ReviewedByUserId { get; private set; }

    public BreakGlassReviewOutcome? ReviewOutcome { get; private set; }

    public string? ReviewNote { get; private set; }

    /// <summary>Waiting for somebody to read the reason. What the review list is made of.</summary>
    public bool NeedsReview => ReviewedAt is null;

    private PharmacyBreakGlassAccess()
    {
    }

    public static PharmacyBreakGlassAccess Open(
        Guid appUserId,
        Guid patientId,
        string reason,
        DateTimeOffset openedAt,
        int windowMinutes = BreakGlassRules.DefaultWindowMinutes,
        Guid? reasonItemId = null)
    {
        if (appUserId == Guid.Empty)
            throw new ArgumentException("A user is required.", nameof(appUserId));

        if (patientId == Guid.Empty)
            throw new ArgumentException("A patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Break-glass access requires a reason.", nameof(reason));

        if (reason.Trim().Length < BreakGlassRules.MinimumReasonLength)
        {
            throw new ArgumentException(
                "The reason has to say something. A word is what somebody types to get past a box.", nameof(reason));
        }

        if (windowMinutes <= 0)
            throw new ArgumentException("A break-glass window is a number of minutes.", nameof(windowMinutes));

        return new PharmacyBreakGlassAccess
        {
            AppUserId = appUserId,
            PatientId = patientId,
            Reason = reason.Trim(),
            ReasonItemId = reasonItemId,
            OpenedAt = openedAt,
            ExpiresAt = openedAt.AddMinutes(windowMinutes),
        };
    }

    /// <summary>Whether it still opens the profile.</summary>
    public bool IsOpenAt(DateTimeOffset at) => at >= OpenedAt && at < ExpiresAt;

    /// <summary>
    /// The safety officer's verdict. A note is required when the answer is anything other than
    /// "appropriate": those are the two that somebody has to act on, and a verdict with no words is
    /// not something anybody can act on.
    /// </summary>
    public void Review(
        BreakGlassReviewOutcome outcome, Guid reviewedByUserId, DateTimeOffset reviewedAt, string? note = null)
    {
        if (reviewedByUserId == Guid.Empty)
            throw new ArgumentException("A reviewing user is required.", nameof(reviewedByUserId));

        if (reviewedByUserId == AppUserId)
            throw new ArgumentException("Break-glass access is not reviewed by the person who opened it.", nameof(reviewedByUserId));

        if (outcome is not BreakGlassReviewOutcome.Appropriate && string.IsNullOrWhiteSpace(note))
            throw new ArgumentException("An outcome other than 'appropriate' requires a note.", nameof(note));

        if (!NeedsReview)
            throw new InvalidOperationException("This access has already been reviewed.");

        ReviewOutcome = outcome;
        ReviewedByUserId = reviewedByUserId;
        ReviewedAt = reviewedAt;
        ReviewNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }
}

/// <summary>The break-glass rules (spec §47; HIS-099), as pure functions.</summary>
public static class BreakGlassRules
{
    /// <summary>
    /// How long one break-glass lasts. Four hours is a shift's work on one patient; a day would make
    /// it a permission, and ten minutes would make pharmacists open it six times and stop reading the
    /// prompt.
    /// </summary>
    public const int DefaultWindowMinutes = 240;

    /// <summary>
    /// Short enough to type in a hurry, long enough that "x" does not get through. The point is not
    /// the length — it is that somebody reading the review list can tell what happened.
    /// </summary>
    public const int MinimumReasonLength = 10;

    /// <summary>
    /// Whether this pharmacist has a working relationship with this patient — an order that reached
    /// pharmacy. Where they have, the profile opens normally; where they have not, opening it is the
    /// thing break-glass exists to record.
    ///
    /// Deliberately about the patient rather than about the user's facility: a pharmacist covering
    /// another site at night is doing their job, and a pharmacist reading the chart of somebody with
    /// no pharmacy order at all is the case worth asking about.
    /// </summary>
    public static bool RequiresBreakGlass(bool patientHasPharmacyOrder) => !patientHasPharmacyOrder;
}
