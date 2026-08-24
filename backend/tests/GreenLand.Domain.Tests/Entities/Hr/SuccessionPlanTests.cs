using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class SuccessionPlanTests
{
    [Fact]
    public void Create_WithEmptyPosition_Throws()
    {
        Assert.Throws<ArgumentException>(() => SuccessionPlan.Create(Guid.Empty, Guid.NewGuid(), RiskLevel.High, null));
    }

    [Fact]
    public void Create_Valid_IsActiveByDefault()
    {
        var plan = SuccessionPlan.Create(Guid.NewGuid(), Guid.NewGuid(), RiskLevel.High, "ICU Nursing Manager");

        Assert.True(plan.IsActive);
        Assert.Equal(RiskLevel.High, plan.RiskOfVacancy);
    }

    [Fact]
    public void UpdateRisk_UpdatesFields()
    {
        var plan = SuccessionPlan.Create(Guid.NewGuid(), Guid.NewGuid(), RiskLevel.Low, null);

        plan.UpdateRisk(RiskLevel.Medium, "Incumbent nearing retirement");

        Assert.Equal(RiskLevel.Medium, plan.RiskOfVacancy);
        Assert.Equal("Incumbent nearing retirement", plan.Notes);
    }

    [Fact]
    public void UpdateCurrentHolder_AllowsClearingToNull()
    {
        var plan = SuccessionPlan.Create(Guid.NewGuid(), Guid.NewGuid(), RiskLevel.Low, null);

        plan.UpdateCurrentHolder(null);

        Assert.Null(plan.CurrentHolderEmployeeId);
    }

    [Fact]
    public void Deactivate_Activate_Roundtrips()
    {
        var plan = SuccessionPlan.Create(Guid.NewGuid(), null, RiskLevel.Low, null);

        plan.Deactivate();
        Assert.False(plan.IsActive);

        plan.Activate();
        Assert.True(plan.IsActive);
    }
}
