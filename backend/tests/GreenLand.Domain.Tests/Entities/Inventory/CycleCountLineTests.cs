using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

public class CycleCountLineTests
{
    private static CycleCount NewCycleCountWithLine(decimal expectedQuantity, out Guid itemId)
    {
        var cycleCount = CycleCount.Create(id => $"CC-{id}", Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow));
        itemId = Guid.NewGuid();
        cycleCount.AddLine(itemId, expectedQuantity);
        return cycleCount;
    }

    [Fact]
    public void Variance_BeforeCounting_IsNull()
    {
        var cycleCount = NewCycleCountWithLine(10m, out _);

        Assert.Null(cycleCount.Lines.First().Variance);
    }

    [Fact]
    public void Variance_PositiveWhenCountedHigherThanExpected()
    {
        var cycleCount = NewCycleCountWithLine(10m, out _);
        cycleCount.Start(false);
        cycleCount.RecordCount(cycleCount.Lines.First().Id, 15m);

        Assert.Equal(5m, cycleCount.Lines.First().Variance);
    }

    [Fact]
    public void Variance_NegativeWhenCountedLowerThanExpected()
    {
        var cycleCount = NewCycleCountWithLine(10m, out _);
        cycleCount.Start(false);
        cycleCount.RecordCount(cycleCount.Lines.First().Id, 4m);

        Assert.Equal(-6m, cycleCount.Lines.First().Variance);
    }

    [Fact]
    public void Variance_ZeroWhenCountedMatchesExpected()
    {
        var cycleCount = NewCycleCountWithLine(10m, out _);
        cycleCount.Start(false);
        cycleCount.RecordCount(cycleCount.Lines.First().Id, 10m);

        Assert.Equal(0m, cycleCount.Lines.First().Variance);
    }

    [Fact]
    public void RecordCount_NegativeCountedQuantity_Throws()
    {
        var cycleCount = NewCycleCountWithLine(10m, out _);
        cycleCount.Start(false);

        Assert.Throws<ArgumentOutOfRangeException>(() => cycleCount.RecordCount(cycleCount.Lines.First().Id, -1m));
    }
}
