using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class DevelopmentActivityTests
{
    [Fact]
    public void Create_Valid_StartsPlanned()
    {
        var activity = CreateValidActivity();

        Assert.Equal(DevelopmentActivityStatus.Planned, activity.Status);
    }

    [Fact]
    public void Start_FromPlanned_Succeeds()
    {
        var activity = CreateValidActivity();

        activity.Start();

        Assert.Equal(DevelopmentActivityStatus.InProgress, activity.Status);
    }

    [Fact]
    public void Start_WhenNotPlanned_Throws()
    {
        var activity = CreateValidActivity();
        activity.Start();

        Assert.Throws<InvalidOperationException>(() => activity.Start());
    }

    [Fact]
    public void Complete_FromPlanned_Succeeds()
    {
        var activity = CreateValidActivity();

        activity.Complete(DateTimeOffset.UtcNow);

        Assert.Equal(DevelopmentActivityStatus.Completed, activity.Status);
    }

    [Fact]
    public void Complete_WhenAlreadyCompleted_Throws()
    {
        var activity = CreateValidActivity();
        activity.Complete(DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => activity.Complete(DateTimeOffset.UtcNow));
    }

    private static DevelopmentActivity CreateValidActivity() =>
        DevelopmentActivity.Create(Guid.NewGuid(), "Complete leadership training", new DateOnly(2026, 6, 1));
}
