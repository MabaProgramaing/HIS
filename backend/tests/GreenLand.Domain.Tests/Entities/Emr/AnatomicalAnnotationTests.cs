using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class AnatomicalAnnotationTests
{
    [Fact]
    public void Create_WithValidCoordinates_Succeeds()
    {
        var annotation = AnatomicalAnnotation.Create(Guid.NewGuid(), BodyMapView.AnteriorBody, 0.5m, 0.3m);

        Assert.Equal(0.5m, annotation.CoordinateX);
        Assert.Equal(0.3m, annotation.CoordinateY);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    public void Create_WithOutOfRangeCoordinateX_Throws(decimal x)
    {
        Assert.Throws<ArgumentException>(() => AnatomicalAnnotation.Create(Guid.NewGuid(), BodyMapView.AnteriorBody, x, 0.5m));
    }

    [Fact]
    public void Create_WithEmptyFindingId_Throws()
    {
        Assert.Throws<ArgumentException>(() => AnatomicalAnnotation.Create(Guid.Empty, BodyMapView.AnteriorBody, 0.5m, 0.5m));
    }
}
