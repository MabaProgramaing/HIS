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
    public void UpdateFindings_UpdatesFields()
    {
        var assessment = Assessment.Create(Guid.NewGuid(), "Nutritional Screening", "Adequate intake", Guid.NewGuid(), DateTimeOffset.UtcNow);

        assessment.UpdateFindings(3, "Low Risk", "Adequate intake, no concerns", "Reassess in 3 months");

        Assert.Equal(3, assessment.Score);
        Assert.Equal("Low Risk", assessment.Interpretation);
        Assert.Equal("Adequate intake, no concerns", assessment.Findings);
        Assert.Equal("Reassess in 3 months", assessment.Notes);
    }

    [Fact]
    public void UpdateFindings_WithEmptyFindings_Throws()
    {
        var assessment = Assessment.Create(Guid.NewGuid(), "Nutritional Screening", "Adequate intake", Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<ArgumentException>(() => assessment.UpdateFindings(null, null, "", null));
    }
}
