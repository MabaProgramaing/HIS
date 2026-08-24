using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class CalibrationAdjustmentTests
{
    [Fact]
    public void Create_WithOutOfRangeAdjustedScore_Throws()
    {
        Assert.Throws<ArgumentException>(() => CalibrationAdjustment.Create(
            Guid.NewGuid(), Guid.NewGuid(), 4.0m, 6.0m, "Manager rated too generously", Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Create_WithEmptyReason_Throws()
    {
        Assert.Throws<ArgumentException>(() => CalibrationAdjustment.Create(
            Guid.NewGuid(), Guid.NewGuid(), 4.0m, 3.5m, "  ", Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Create_Valid_PreservesOriginalAndAdjustedSeparately()
    {
        var adjustment = CalibrationAdjustment.Create(
            Guid.NewGuid(), Guid.NewGuid(), 4.0m, 3.5m, "Department-wide rating skew", Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Equal(4.0m, adjustment.OriginalScore);
        Assert.Equal(3.5m, adjustment.AdjustedScore);
    }
}
