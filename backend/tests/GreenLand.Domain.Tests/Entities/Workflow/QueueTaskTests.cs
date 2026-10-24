using GreenLand.Domain.Entities.Workflow;

namespace GreenLand.Domain.Tests.Entities.Workflow;

public class QueueTaskTests
{
    private static readonly DateTimeOffset Due = new(2026, 10, 9, 8, 0, 0, TimeSpan.Zero);

    private static QueueTask Task(int grace = 30, int? every = null, DateTimeOffset? until = null, Guid? assignee = null) =>
        QueueTask.Create("emr", "Patient", Guid.NewGuid().ToString(), "emr:ward:1", "Reposition patient", Due, grace,
            assigneeId: assignee, repeatEveryMinutes: every, repeatUntil: until);

    [Fact]
    public void ATaskStartsInTheQueue_OrWithItsNurse()
    {
        Assert.Equal(QueueTaskStatus.Open, Task().Status);
        Assert.Equal(QueueTaskStatus.Claimed, Task(assignee: Guid.NewGuid()).Status);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 1)]
    [InlineData(29, 1)]
    [InlineData(30, 2)]
    public void TheEscalationLevel_FollowsTheDueTimeAndGrace(int minutesAfterDue, int level)
    {
        Assert.Equal(level, Task().DueEscalationLevel(Due.AddMinutes(minutesAfterDue)));
    }

    [Fact]
    public void EscalationOnlyMovesUp_AndStopsWhenTheTaskCloses()
    {
        var task = Task();
        task.MarkEscalated(Due.AddHours(1));
        task.MarkOverdueNotified(Due.AddHours(2));
        Assert.Equal(2, task.EscalationLevel);

        task.Complete(Guid.NewGuid(), Due.AddHours(2), null);
        Assert.Equal(0, task.DueEscalationLevel(Due.AddHours(3)));
    }

    [Fact]
    public void ARepeatingTask_HandsOnItsNextOccurrence_UntilItsEnd()
    {
        var task = Task(every: 60, until: Due.AddHours(1));

        var next = task.Complete(Guid.NewGuid(), Due, "done");
        Assert.NotNull(next);
        Assert.Equal(Due.AddHours(1), next!.DueAt);
        Assert.Equal(task.SeriesId, next.SeriesId);
        Assert.Equal(QueueTaskStatus.Open, next.Status);

        Assert.Null(next.Complete(Guid.NewGuid(), Due.AddHours(1), null));
    }

    [Fact]
    public void CancellingTheSeries_StopsIt_AndAClosedTaskCannotChange()
    {
        var task = Task(every: 60, until: Due.AddHours(5));

        Assert.Null(task.Cancel(Guid.NewGuid(), Due, null, "No longer needed", wholeSeries: true));
        Assert.Throws<InvalidOperationException>(() => task.Claim(Guid.NewGuid(), Due));
        Assert.Throws<InvalidOperationException>(() => task.Complete(Guid.NewGuid(), Due, null));
    }

    [Fact]
    public void RepetitionNeedsAPositiveIntervalAndAnEndAfterTheStart()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Task(every: 0));
        Assert.Throws<ArgumentException>(() => Task(until: Due.AddHours(1)));
        Assert.Throws<ArgumentException>(() => Task(every: 60, until: Due.AddHours(-1)));
    }
}
