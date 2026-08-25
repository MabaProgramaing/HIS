using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class TrainingSessionTests
{
    private static readonly DateOnly Start = new(2026, 3, 1);
    private static readonly DateOnly End = new(2026, 3, 5);

    [Fact]
    public void Create_WithEndBeforeStart_Throws()
    {
        Assert.Throws<ArgumentException>(() => TrainingSession.Create(
            Guid.NewGuid(), TrainingDeliveryMode.Classroom, Start, Start.AddDays(-1), null, null, null, null));
    }

    [Fact]
    public void Create_WithZeroCapacity_Throws()
    {
        Assert.Throws<ArgumentException>(() => TrainingSession.Create(
            Guid.NewGuid(), TrainingDeliveryMode.Classroom, Start, End, null, null, 0, null));
    }

    [Fact]
    public void Create_WithNegativeCost_Throws()
    {
        Assert.Throws<ArgumentException>(() => TrainingSession.Create(
            Guid.NewGuid(), TrainingDeliveryMode.External, Start, End, null, null, null, -50));
    }

    [Fact]
    public void Complete_FromScheduled_Succeeds()
    {
        var session = CreateValidSession();

        session.Complete();

        Assert.Equal(TrainingSessionStatus.Completed, session.Status);
    }

    [Fact]
    public void Complete_WhenNotScheduled_Throws()
    {
        var session = CreateValidSession();
        session.Cancel();

        Assert.Throws<InvalidOperationException>(() => session.Complete());
    }

    [Fact]
    public void Cancel_WhenNotScheduled_Throws()
    {
        var session = CreateValidSession();
        session.Complete();

        Assert.Throws<InvalidOperationException>(() => session.Cancel());
    }

    private static TrainingSession CreateValidSession() => TrainingSession.Create(
        Guid.NewGuid(), TrainingDeliveryMode.Classroom, Start, End, "Main Auditorium", "Dr. Smith", 20, 100m);
}
