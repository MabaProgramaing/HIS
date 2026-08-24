using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class ClinicalNoteAmendmentTests
{
    [Fact]
    public void Create_WithValidRequest_Succeeds()
    {
        var amendment = ClinicalNoteAmendment.Create(
            Guid.NewGuid(), ClinicalNoteAmendmentType.Correction, "Corrected dosage to 10mg.", "Original dosage was a typo.",
            Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Equal(ClinicalNoteAmendmentType.Correction, amendment.AmendmentType);
    }

    [Fact]
    public void Create_WithEmptyReason_Throws()
    {
        Assert.Throws<ArgumentException>(() => ClinicalNoteAmendment.Create(
            Guid.NewGuid(), ClinicalNoteAmendmentType.Addendum, "Additional note.", "", Guid.NewGuid(), DateTimeOffset.UtcNow));
    }
}
