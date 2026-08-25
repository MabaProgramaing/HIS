using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class PerformanceReviewCycleTests
{
    private static readonly DateOnly Start = new(2026, 1, 1);
    private static readonly DateOnly End = new(2026, 12, 31);

    [Fact]
    public void Create_WithWeightsNotSummingTo100_Throws()
    {
        Assert.Throws<ArgumentException>(() => PerformanceReviewCycle.Create("2026 Annual", Start, End, 40, 30, 20, 5));
    }

    [Fact]
    public void Create_WithNegativeWeight_Throws()
    {
        Assert.Throws<ArgumentException>(() => PerformanceReviewCycle.Create("2026 Annual", Start, End, -10, 40, 30, 40));
    }

    [Fact]
    public void Create_WithEndBeforeStart_Throws()
    {
        Assert.Throws<ArgumentException>(() => PerformanceReviewCycle.Create("2026 Annual", End, Start, 40, 30, 20, 10));
    }

    [Fact]
    public void Create_WithValidWeights_StartsAsDraft()
    {
        var cycle = CreateValidCycle();

        Assert.Equal(PerformanceReviewCycleStatus.Draft, cycle.Status);
    }

    [Fact]
    public void Activate_FromDraft_Succeeds()
    {
        var cycle = CreateValidCycle();

        cycle.Activate();

        Assert.Equal(PerformanceReviewCycleStatus.Active, cycle.Status);
    }

    [Fact]
    public void Activate_WhenNotDraft_Throws()
    {
        var cycle = CreateValidCycle();
        cycle.Activate();

        Assert.Throws<InvalidOperationException>(() => cycle.Activate());
    }

    [Fact]
    public void Close_FromActive_Succeeds()
    {
        var cycle = CreateValidCycle();
        cycle.Activate();

        cycle.Close();

        Assert.Equal(PerformanceReviewCycleStatus.Closed, cycle.Status);
    }

    [Fact]
    public void Close_WhenNotActive_Throws()
    {
        var cycle = CreateValidCycle();

        Assert.Throws<InvalidOperationException>(() => cycle.Close());
    }

    [Fact]
    public void UpdateWeights_WhenNotDraft_Throws()
    {
        var cycle = CreateValidCycle();
        cycle.Activate();

        Assert.Throws<InvalidOperationException>(() => cycle.UpdateWeights(25, 25, 25, 25));
    }

    [Fact]
    public void UpdateWeights_WhileDraft_Succeeds()
    {
        var cycle = CreateValidCycle();

        cycle.UpdateWeights(25, 25, 25, 25);

        Assert.Equal(25m, cycle.GoalsWeight);
    }

    private static PerformanceReviewCycle CreateValidCycle() => PerformanceReviewCycle.Create("2026 Annual Review", Start, End, 40, 30, 20, 10);
}
