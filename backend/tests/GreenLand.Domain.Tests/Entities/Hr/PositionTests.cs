using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class PositionTests
{
    [Fact]
    public void MarkPartiallyFilled_WhenVacant_SetsStatus()
    {
        var position = CreateValidPosition();

        position.MarkPartiallyFilled();

        Assert.Equal(PositionStatus.PartiallyFilled, position.Status);
    }

    [Fact]
    public void MarkPartiallyFilled_WhenFilled_SetsStatus()
    {
        var position = CreateValidPosition();
        position.MarkFilled();

        position.MarkPartiallyFilled();

        Assert.Equal(PositionStatus.PartiallyFilled, position.Status);
    }

    [Fact]
    public void MarkPartiallyFilled_WhenFrozen_Throws()
    {
        var position = CreateValidPosition();
        position.Freeze();

        Assert.Throws<InvalidOperationException>(() => position.MarkPartiallyFilled());
    }

    [Fact]
    public void ScheduleForFuture_WhenVacant_SetsStatusAndEffectiveDate()
    {
        var position = CreateValidPosition();
        var effectiveDate = new DateOnly(2027, 1, 1);

        position.ScheduleForFuture(effectiveDate);

        Assert.Equal(PositionStatus.Future, position.Status);
        Assert.Equal(effectiveDate, position.EffectiveDate);
    }

    [Fact]
    public void ScheduleForFuture_WhenNotVacant_Throws()
    {
        var position = CreateValidPosition();
        position.MarkFilled();

        Assert.Throws<InvalidOperationException>(() => position.ScheduleForFuture(new DateOnly(2027, 1, 1)));
    }

    [Fact]
    public void OpenForHiring_WhenFuture_SetsVacantAndClearsEffectiveDate()
    {
        var position = CreateValidPosition();
        position.ScheduleForFuture(new DateOnly(2027, 1, 1));

        position.OpenForHiring();

        Assert.Equal(PositionStatus.Vacant, position.Status);
        Assert.Null(position.EffectiveDate);
    }

    [Fact]
    public void OpenForHiring_WhenNotFuture_Throws()
    {
        var position = CreateValidPosition();

        Assert.Throws<InvalidOperationException>(() => position.OpenForHiring());
    }

    private static Position CreateValidPosition() =>
        Position.Create(
            "POS-0001", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), PositionEmploymentType.FullTime);
}
