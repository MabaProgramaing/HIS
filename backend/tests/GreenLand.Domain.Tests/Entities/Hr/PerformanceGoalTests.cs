using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class PerformanceGoalTests
{
    private static readonly DateOnly DueDate = new(2026, 12, 31);

    [Fact]
    public void Create_WithOutOfRangeWeight_Throws()
    {
        Assert.Throws<ArgumentException>(() => PerformanceGoal.Create(
            Guid.NewGuid(), Guid.NewGuid(), GoalLevel.Individual, "Reduce readmission rate", "Percent", "Below 5%", null, 0, DueDate));
    }

    [Fact]
    public void Activate_FromDraft_Succeeds()
    {
        var goal = CreateValidGoal();

        goal.Activate();

        Assert.Equal(PerformanceGoalStatus.Active, goal.Status);
    }

    [Fact]
    public void Activate_WhenNotDraft_Throws()
    {
        var goal = CreateValidGoal();
        goal.Activate();

        Assert.Throws<InvalidOperationException>(() => goal.Activate());
    }

    [Fact]
    public void ApplyProgressUpdate_WhenNotActive_Throws()
    {
        var goal = CreateValidGoal();

        Assert.Throws<InvalidOperationException>(() => goal.ApplyProgressUpdate(50, "Halfway there"));
    }

    [Fact]
    public void ApplyProgressUpdate_WithOutOfRangePercent_Throws()
    {
        var goal = CreateValidGoal();
        goal.Activate();

        Assert.Throws<ArgumentException>(() => goal.ApplyProgressUpdate(150, null));
    }

    [Fact]
    public void ApplyProgressUpdate_FoldsIntoCurrentState()
    {
        var goal = CreateValidGoal();
        goal.Activate();

        goal.ApplyProgressUpdate(60, "60% of target reached");

        Assert.Equal(60m, goal.ProgressPercent);
        Assert.Equal("60% of target reached", goal.LatestEvidence);
    }

    [Fact]
    public void Complete_SetsProgressTo100()
    {
        var goal = CreateValidGoal();
        goal.Activate();
        goal.ApplyProgressUpdate(80, null);

        goal.Complete();

        Assert.Equal(PerformanceGoalStatus.Completed, goal.Status);
        Assert.Equal(100m, goal.ProgressPercent);
    }

    [Fact]
    public void Cancel_WhenAlreadyCompleted_Throws()
    {
        var goal = CreateValidGoal();
        goal.Activate();
        goal.Complete();

        Assert.Throws<InvalidOperationException>(() => goal.Cancel());
    }

    [Fact]
    public void SetManagerRating_OutOfRange_Throws()
    {
        var goal = CreateValidGoal();

        Assert.Throws<ArgumentException>(() => goal.SetManagerRating(6));
    }

    [Fact]
    public void SetEmployeeRating_InRange_Succeeds()
    {
        var goal = CreateValidGoal();

        goal.SetEmployeeRating(4.5m);

        Assert.Equal(4.5m, goal.EmployeeRating);
    }

    private static PerformanceGoal CreateValidGoal() => PerformanceGoal.Create(
        Guid.NewGuid(), Guid.NewGuid(), GoalLevel.Individual, "Reduce readmission rate", "Percent", "Below 5%", "8%", 30, DueDate);
}
