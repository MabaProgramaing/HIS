using GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.WorkforcePlanning.Scenarios;

/// <summary>First test coverage for the projector behind the P2 gap-analysis finding "no cross-scenario
/// workforce-planning comparison" (spec §86) -- proves the linear attrition/hiring/salary-override math
/// against a real current baseline computed by the same <c>WorkforcePlanningCalculator</c> the live summary
/// uses.</summary>
public sealed class WorkforcePlanningScenarioProjectorTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private static readonly DateTimeOffset Now = new(2026, 6, 15, 0, 0, 0, TimeSpan.Zero);

    private (Organization Organization, Facility Facility, OrgUnit OrgUnit) SeedTwoFilledPositionsWithPayroll(decimal totalAnnualLaborCost)
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);

        var position1 = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position1.MarkFilled();
        var position2 = Position.Create("POS2", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position2.MarkFilled();

        var employee1 = Employee.Create(
            "EMP1", PersonName.Create("Test", "One"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position1.Id, 1.0m);
        var employee2 = Employee.Create(
            "EMP2", PersonName.Create("Test", "Two"), Gender.Male, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position2.Id, 1.0m);

        var run = PayrollRun.Create("PR1", facility.Id, PayrollRunType.Regular, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null);
        var payslip1 = Payslip.Create(run.Id, employee1.Id, position1.Id, totalAnnualLaborCost / 2m);
        payslip1.Recalculate(totalAnnualLaborCost / 2m, 0m, 0m);
        var payslip2 = Payslip.Create(run.Id, employee2.Id, position2.Id, totalAnnualLaborCost / 2m);
        payslip2.Recalculate(totalAnnualLaborCost / 2m, 0m, 0m);

        _fixture.DbContext.AddRange(
            organization, facility, jobFamily, job, orgUnit, position1, position2, employee1, employee2, run, payslip1, payslip2);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (organization, facility, orgUnit);
    }

    [Fact]
    public async Task ProjectAsync_AppliesAttritionAndPlannedHiring_OverAOneYearHorizon()
    {
        var (_, facility, orgUnit) = SeedTwoFilledPositionsWithPayroll(200000m);

        // 50% annual attrition over 1 year on a headcount of 2 -> loses 1; +2 planned net hiring -> ends at 3.
        var scenario = WorkforcePlanningScenario.Create(
            "Growth", facility.Id, orgUnit.Id, new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 1), 50m, 2, null, null);

        var comparison = await WorkforcePlanningScenarioProjector.ProjectAsync(
            _fixture.DbContext, new MutableDateTimeProvider(Now), scenario, CancellationToken.None);

        Assert.Equal(2, comparison.CurrentHeadcount);
        Assert.Equal(3, comparison.ProjectedHeadcount);
        Assert.Equal(200000m, comparison.CurrentAnnualLaborCost);
    }

    [Fact]
    public async Task ProjectAsync_WithNoAssumedSalary_UsesCurrentAverageCostPerHead()
    {
        var (_, facility, orgUnit) = SeedTwoFilledPositionsWithPayroll(200000m);

        // No attrition, no hiring change -> headcount stays at 2; average cost per head is 100,000.
        var scenario = WorkforcePlanningScenario.Create(
            "Steady State", facility.Id, orgUnit.Id, new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 1), 0m, 0, null, null);

        var comparison = await WorkforcePlanningScenarioProjector.ProjectAsync(
            _fixture.DbContext, new MutableDateTimeProvider(Now), scenario, CancellationToken.None);

        Assert.Equal(2, comparison.ProjectedHeadcount);
        Assert.Equal(200000m, comparison.ProjectedAnnualLaborCost);
    }

    [Fact]
    public async Task ProjectAsync_WithAssumedSalaryOverride_UsesItInsteadOfCurrentAverage()
    {
        var (_, facility, orgUnit) = SeedTwoFilledPositionsWithPayroll(200000m);

        var scenario = WorkforcePlanningScenario.Create(
            "Raise Round", facility.Id, orgUnit.Id, new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 1), 0m, 0, 120000m, null);

        var comparison = await WorkforcePlanningScenarioProjector.ProjectAsync(
            _fixture.DbContext, new MutableDateTimeProvider(Now), scenario, CancellationToken.None);

        Assert.Equal(2, comparison.ProjectedHeadcount);
        Assert.Equal(240000m, comparison.ProjectedAnnualLaborCost);
    }

    public void Dispose() => _fixture.Dispose();
}
