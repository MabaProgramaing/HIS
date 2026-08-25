using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class PerformanceImprovementPlanTests
{
    private static readonly DateOnly Start = new(2026, 1, 1);
    private static readonly DateOnly End = new(2026, 3, 31);

    [Fact]
    public void Create_WithEndBeforeStart_Throws()
    {
        Assert.Throws<ArgumentException>(() => PerformanceImprovementPlan.Create(
            Guid.NewGuid(), Guid.NewGuid(), "Missed deadlines", "Consistent on-time delivery", null, End, Start));
    }

    [Fact]
    public void Create_Valid_StartsInProgress()
    {
        var plan = CreateValidPlan();

        Assert.Equal(PipOutcome.InProgress, plan.Outcome);
    }

    [Fact]
    public void Extend_WhenNotInProgress_Throws()
    {
        var plan = CreateValidPlan();
        plan.Close(PipOutcome.Successful, "Improved", false, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => plan.Extend(End.AddMonths(1)));
    }

    [Fact]
    public void Extend_WithEarlierDate_Throws()
    {
        var plan = CreateValidPlan();

        Assert.Throws<ArgumentException>(() => plan.Extend(Start));
    }

    [Fact]
    public void Extend_Valid_MovesToExtended()
    {
        var plan = CreateValidPlan();

        plan.Extend(End.AddMonths(1));

        Assert.Equal(PipOutcome.Extended, plan.Outcome);
    }

    [Fact]
    public void Close_AsSuccessfulWithOpenObjectives_Throws()
    {
        var plan = CreateValidPlan();

        Assert.Throws<InvalidOperationException>(() => plan.Close(PipOutcome.Successful, null, true, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Close_AsUnsuccessfulWithOpenObjectives_Succeeds()
    {
        var plan = CreateValidPlan();

        plan.Close(PipOutcome.Unsuccessful, "No improvement observed", true, DateTimeOffset.UtcNow);

        Assert.Equal(PipOutcome.Unsuccessful, plan.Outcome);
    }

    [Fact]
    public void Close_WithInProgressAsTargetOutcome_Throws()
    {
        var plan = CreateValidPlan();

        Assert.Throws<ArgumentException>(() => plan.Close(PipOutcome.InProgress, null, false, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Close_WhenAlreadyClosed_Throws()
    {
        var plan = CreateValidPlan();
        plan.Close(PipOutcome.Successful, null, false, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => plan.Close(PipOutcome.Successful, null, false, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Close_FromExtended_Succeeds()
    {
        var plan = CreateValidPlan();
        plan.Extend(End.AddMonths(1));

        plan.Close(PipOutcome.Successful, "Turned it around", false, DateTimeOffset.UtcNow);

        Assert.Equal(PipOutcome.Successful, plan.Outcome);
    }

    private static PerformanceImprovementPlan CreateValidPlan() => PerformanceImprovementPlan.Create(
        Guid.NewGuid(), Guid.NewGuid(), "Missed deadlines", "Consistent on-time delivery", "Weekly coaching", Start, End);
}
