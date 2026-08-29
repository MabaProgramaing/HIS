using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class WorkforcePlanningScenarioTests
{
    private static readonly DateOnly PeriodStart = new(2026, 1, 1);
    private static readonly DateOnly PeriodEnd = new(2026, 12, 31);

    [Fact]
    public void Create_SetsFieldsAndIsActive()
    {
        var scenario = WorkforcePlanningScenario.Create(
            "Baseline 2026", null, null, PeriodStart, PeriodEnd, 8m, 5, 45000m, "Notes");

        Assert.Equal("Baseline 2026", scenario.Name);
        Assert.Equal(8m, scenario.AssumedAnnualAttritionRatePercent);
        Assert.Equal(5, scenario.PlannedNetHeadcountChange);
        Assert.Equal(45000m, scenario.AssumedAverageAnnualSalary);
        Assert.True(scenario.IsActive);
    }

    [Fact]
    public void Create_WithBlankName_Throws()
    {
        Assert.Throws<ArgumentException>(() => WorkforcePlanningScenario.Create("  ", null, null, PeriodStart, PeriodEnd, 8m, 0, null, null));
    }

    [Fact]
    public void Create_WithPeriodEndNotAfterStart_Throws()
    {
        Assert.Throws<ArgumentException>(() => WorkforcePlanningScenario.Create("S1", null, null, PeriodEnd, PeriodStart, 8m, 0, null, null));
    }

    [Fact]
    public void Create_WithNegativeAttritionRate_Throws()
    {
        Assert.Throws<ArgumentException>(() => WorkforcePlanningScenario.Create("S1", null, null, PeriodStart, PeriodEnd, -1m, 0, null, null));
    }

    [Fact]
    public void Create_WithZeroAssumedSalary_Throws()
    {
        Assert.Throws<ArgumentException>(() => WorkforcePlanningScenario.Create("S1", null, null, PeriodStart, PeriodEnd, 8m, 0, 0m, null));
    }

    [Fact]
    public void Update_ChangesContentButKeepsScopeUnchanged()
    {
        var facilityId = Guid.NewGuid();
        var scenario = WorkforcePlanningScenario.Create("S1", facilityId, null, PeriodStart, PeriodEnd, 8m, 0, null, null);

        scenario.Update("S1 revised", PeriodStart, PeriodEnd.AddMonths(6), 10m, 3, 50000m, "Updated notes");

        Assert.Equal("S1 revised", scenario.Name);
        Assert.Equal(10m, scenario.AssumedAnnualAttritionRatePercent);
        Assert.Equal(3, scenario.PlannedNetHeadcountChange);
        Assert.Equal(50000m, scenario.AssumedAverageAnnualSalary);
        Assert.Equal(facilityId, scenario.FacilityId);
    }

    [Fact]
    public void Deactivate_SetsIsActiveFalse()
    {
        var scenario = WorkforcePlanningScenario.Create("S1", null, null, PeriodStart, PeriodEnd, 8m, 0, null, null);

        scenario.Deactivate();

        Assert.False(scenario.IsActive);
    }
}
