namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Discharge-summary lifecycle (spec §49). A draft is still being written; submitting it for
/// review freezes the text while a second clinician reads it; finalising signs it into the record.
/// After that the content only changes by amendment, never in place.
/// </summary>
public enum DischargeSummaryStatus
{
    Draft = 1,
    Final = 2,
    InReview = 3,
    Amended = 4,
}
