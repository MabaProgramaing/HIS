using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class CareerDevelopmentPlanTests
{
    [Fact]
    public void Create_Valid_StartsActive()
    {
        var plan = CreateValidPlan();

        Assert.Equal(CareerDevelopmentPlanStatus.Active, plan.Status);
    }

    [Fact]
    public void MarkAchieved_FromActive_Succeeds()
    {
        var plan = CreateValidPlan();

        plan.MarkAchieved();

        Assert.Equal(CareerDevelopmentPlanStatus.Achieved, plan.Status);
    }

    [Fact]
    public void MarkAchieved_WhenNotActive_Throws()
    {
        var plan = CreateValidPlan();
        plan.MarkAchieved();

        Assert.Throws<InvalidOperationException>(() => plan.MarkAchieved());
    }

    [Fact]
    public void Cancel_WhenNotActive_Throws()
    {
        var plan = CreateValidPlan();
        plan.Cancel();

        Assert.Throws<InvalidOperationException>(() => plan.Cancel());
    }

    [Fact]
    public void Update_WhenNotActive_Throws()
    {
        var plan = CreateValidPlan();
        plan.MarkAchieved();

        Assert.Throws<InvalidOperationException>(() => plan.Update("Nursing Director", null, null));
    }

    private static CareerDevelopmentPlan CreateValidPlan() =>
        CareerDevelopmentPlan.Create(Guid.NewGuid(), "Become Nursing Supervisor", Guid.NewGuid(), null);
}
