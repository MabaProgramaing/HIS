using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios;

/// <summary>Projects one <see cref="WorkforcePlanningScenario"/>'s outcome at its own <c>PeriodEnd</c> from
/// today's real headcount/labor-cost baseline (reusing <see cref="WorkforcePlanningCalculator"/>, the same
/// real-entity computation the ordinary summary uses -- no separate, potentially-diverging data source).
/// Deliberately a linear, first-order projection (not compounding/actuarial): a scenario is a what-if input a
/// planner supplies, not a statistical model this codebase has the historical time-series to support --
/// matching <see cref="WorkforcePlanningCalculator"/>'s own documented "no forecast this build can honestly
/// support" stance for the live summary.</summary>
public static class WorkforcePlanningScenarioProjector
{
    public static async Task<WorkforcePlanningScenarioComparisonDto> ProjectAsync(
        IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider, WorkforcePlanningScenario scenario, CancellationToken cancellationToken)
    {
        var baseline = await WorkforcePlanningCalculator.ComputeAsync(
            dbContext, dateTimeProvider, scenario.PeriodStart, scenario.PeriodEnd, scenario.FacilityId, scenario.OrgUnitId,
            retirementAge: 60, retirementRiskWindowYears: 5, cancellationToken);

        var currentHeadcount = baseline.Rows.Sum(r => r.CurrentHeadcount);
        var currentAnnualLaborCost = baseline.Rows.Sum(r => r.LaborCost);

        var years = Math.Max(0m, (scenario.PeriodEnd.DayNumber - scenario.PeriodStart.DayNumber) / 365.25m);
        var attritionLoss = (int)Math.Round(currentHeadcount * (scenario.AssumedAnnualAttritionRatePercent / 100m) * years, MidpointRounding.AwayFromZero);
        var projectedHeadcount = Math.Max(0, currentHeadcount - attritionLoss + scenario.PlannedNetHeadcountChange);

        var currentAverageAnnualCostPerHead = currentHeadcount == 0 ? 0m : currentAnnualLaborCost / currentHeadcount;
        var averageAnnualCostPerHead = scenario.AssumedAverageAnnualSalary ?? currentAverageAnnualCostPerHead;
        var projectedAnnualLaborCost = Math.Round(projectedHeadcount * averageAnnualCostPerHead, 2);

        var facilityName = baseline.Rows.FirstOrDefault(r => r.FacilityId == scenario.FacilityId)?.FacilityName;
        var orgUnitName = baseline.Rows.FirstOrDefault(r => r.OrgUnitId == scenario.OrgUnitId)?.OrgUnitName;

        return new WorkforcePlanningScenarioComparisonDto(
            scenario.Id, scenario.Name, scenario.FacilityId, facilityName, scenario.OrgUnitId, orgUnitName,
            scenario.PeriodStart, scenario.PeriodEnd, scenario.AssumedAnnualAttritionRatePercent, scenario.PlannedNetHeadcountChange,
            scenario.AssumedAverageAnnualSalary, currentHeadcount, Math.Round(currentAnnualLaborCost, 2),
            projectedHeadcount, projectedAnnualLaborCost);
    }
}
