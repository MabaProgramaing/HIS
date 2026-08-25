using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class SuccessionCandidateTests
{
    [Fact]
    public void Create_WithEmptyEmployee_Throws()
    {
        Assert.Throws<ArgumentException>(() => SuccessionCandidate.Create(
            Guid.NewGuid(), Guid.Empty, SuccessionReadinessLevel.ReadyNow, PotentialRating.High, RiskLevel.Low, null));
    }

    [Fact]
    public void Create_Valid_SetsFields()
    {
        var candidate = SuccessionCandidate.Create(
            Guid.NewGuid(), Guid.NewGuid(), SuccessionReadinessLevel.ReadyIn1Year, PotentialRating.High, RiskLevel.Medium, "Needs finance exposure");

        Assert.Equal(SuccessionReadinessLevel.ReadyIn1Year, candidate.ReadinessLevel);
        Assert.Equal(PotentialRating.High, candidate.PotentialRating);
        Assert.Equal(RiskLevel.Medium, candidate.RetentionRisk);
    }

    [Fact]
    public void UpdateAssessment_UpdatesFields()
    {
        var candidate = SuccessionCandidate.Create(
            Guid.NewGuid(), Guid.NewGuid(), SuccessionReadinessLevel.DevelopmentRequired, PotentialRating.Medium, RiskLevel.Low, null);

        candidate.UpdateAssessment(SuccessionReadinessLevel.ReadyNow, PotentialRating.High, RiskLevel.High, "Flight risk -- competing offer");

        Assert.Equal(SuccessionReadinessLevel.ReadyNow, candidate.ReadinessLevel);
        Assert.Equal(PotentialRating.High, candidate.PotentialRating);
        Assert.Equal(RiskLevel.High, candidate.RetentionRisk);
        Assert.Equal("Flight risk -- competing offer", candidate.DevelopmentNeeds);
    }
}
