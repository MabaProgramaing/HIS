using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class WoundAssessmentTests
{
    [Fact]
    public void Create_RaisesDomainEvent()
    {
        var assessment = WoundAssessment.Create(Guid.NewGuid(), "Left heel, lateral aspect", "Pressure Injury", Guid.NewGuid(), DateTimeOffset.UtcNow, stage: "Stage II");

        Assert.Equal("Stage II", assessment.Stage);
        Assert.Single(assessment.DomainEvents);
    }

    [Fact]
    public void Create_WithEmptyLocation_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            WoundAssessment.Create(Guid.NewGuid(), "", "Pressure Injury", Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Create_WithEmptyWoundType_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            WoundAssessment.Create(Guid.NewGuid(), "Left heel", "", Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(11)]
    public void Create_WithPainOutOfRange_Throws(int pain)
    {
        Assert.Throws<ArgumentException>(() =>
            WoundAssessment.Create(Guid.NewGuid(), "Left heel", "Pressure Injury", Guid.NewGuid(), DateTimeOffset.UtcNow, pain: pain));
    }
}
