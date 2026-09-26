using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Tests.Features.Emr.DischargeSummaries;

/// <summary>
/// Discharge-summary review and amendment (spec §49). The point of the review state is that the
/// text is frozen while a second clinician reads it, and the point of amendment is that a signed
/// summary is never rewritten -- changes accumulate underneath it.
/// </summary>
public class DischargeSummaryReviewTests
{
    [Fact]
    public void ASummaryUnderReviewCannotBeEdited()
    {
        var summary = Draft();
        summary.SubmitForReview(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Equal(DischargeSummaryStatus.InReview, summary.Status);
        Assert.Throws<InvalidOperationException>(() => UpdateContent(summary, "Changed while under review"));
    }

    [Fact]
    public void ReturningForChangesPutsItBackInDraftWithTheReasonRecorded()
    {
        var summary = Draft();
        summary.SubmitForReview(Guid.NewGuid(), DateTimeOffset.UtcNow);
        summary.ReturnForChanges(Guid.NewGuid(), DateTimeOffset.UtcNow, "Hospital course is too thin");

        Assert.Equal(DischargeSummaryStatus.Draft, summary.Status);
        Assert.Equal("Hospital course is too thin", summary.ReturnedForChangesReason);

        UpdateContent(summary, "Expanded hospital course");
        Assert.Equal("Expanded hospital course", summary.HospitalCourse);
    }

    [Fact]
    public void ReturningRequiresAReason()
    {
        var summary = Draft();
        summary.SubmitForReview(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<ArgumentException>(() => summary.ReturnForChanges(Guid.NewGuid(), DateTimeOffset.UtcNow, "  "));
    }

    [Fact]
    public void ASignedSummaryIsAmendedAdditively_NeverRewritten()
    {
        var summary = Draft();
        UpdateContent(summary, "Admitted with chest pain, treated, discharged well");
        summary.Finalize(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => UpdateContent(summary, "Rewritten"));

        summary.Amend(Guid.NewGuid(), DateTimeOffset.UtcNow, "Troponin peaked at 0.9", "Result arrived after discharge");

        Assert.Equal(DischargeSummaryStatus.Amended, summary.Status);
        Assert.Equal("Admitted with chest pain, treated, discharged well", summary.HospitalCourse);
        Assert.Contains("Troponin peaked at 0.9", summary.Amendments);
        Assert.Contains("Result arrived after discharge", summary.Amendments);

        summary.Amend(Guid.NewGuid(), DateTimeOffset.UtcNow, "Cardiology follow-up booked", "Appointment confirmed");

        Assert.Contains("Troponin peaked at 0.9", summary.Amendments);
        Assert.Contains("Cardiology follow-up booked", summary.Amendments);
    }

    [Fact]
    public void ADraftCanStillBeFinalizedDirectly_ReviewIsOptional()
    {
        var summary = Draft();
        summary.Finalize(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Equal(DischargeSummaryStatus.Final, summary.Status);
        Assert.Null(summary.SubmittedForReviewAt);
    }

    private static DischargeSummary Draft() =>
        DischargeSummary.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow);

    private static void UpdateContent(DischargeSummary summary, string hospitalCourse) =>
        summary.UpdateContent(
            null, null, null, null, null, null, null, null, null, null,
            hospitalCourse, null, null, null, null, null, null);
}
