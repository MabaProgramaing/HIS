using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class AssessmentTests
{
    [Fact]
    public void Create_RaisesDomainEvent()
    {
        var assessment = Assessment.Create(Guid.NewGuid(), "Fall Risk", "Unsteady gait observed", Guid.NewGuid(), DateTimeOffset.UtcNow, score: 8, interpretation: "High Risk");

        Assert.Equal("Fall Risk", assessment.AssessmentType);
        Assert.Equal(8, assessment.Score);
        Assert.Single(assessment.DomainEvents);
    }

    [Fact]
    public void Create_WithEmptyAssessmentType_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            Assessment.Create(Guid.NewGuid(), "", "Findings", Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Create_WithEmptyFindings_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            Assessment.Create(Guid.NewGuid(), "Pain Assessment", "", Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Create_WithoutAssessor_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            Assessment.Create(Guid.NewGuid(), "Pain Assessment", "Findings", Guid.Empty, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void CreateCorrection_KeepsTheInstrumentAndTime_AndLinksTheOriginal()
    {
        var at = DateTimeOffset.UtcNow.AddHours(-1);
        var original = Assessment.Create(Guid.NewGuid(), "Nutritional Screening", "Adequate intake", Guid.NewGuid(), at, score: 30);

        var correction = original.CreateCorrection(Guid.NewGuid(), 3, "Low Risk", "Adequate intake, no concerns", "Reassess in 3 months");

        Assert.Equal(original.Id, correction.CorrectsAssessmentId);
        Assert.Equal("Nutritional Screening", correction.AssessmentType);
        Assert.Equal(at, correction.AssessedAt);
        Assert.Equal(3, correction.Score);
        Assert.Equal(30, original.Score);
    }

    [Fact]
    public void CreateCorrection_WithEmptyFindings_Throws_AndAWithdrawnAssessmentCannotBeCorrected()
    {
        var assessment = Assessment.Create(Guid.NewGuid(), "Nutritional Screening", "Adequate intake", Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<ArgumentException>(() => assessment.CreateCorrection(Guid.NewGuid(), null, null, "", null));

        assessment.MarkEnteredInError(Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid(), "Duplicate entry");
        Assert.Throws<InvalidOperationException>(() => assessment.CreateCorrection(Guid.NewGuid(), null, null, "x", null));
    }
}
