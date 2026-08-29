using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios.Commands.UpdateScenario;

/// <summary>An ordinary in-place edit -- unlike <see cref="Domain.Entities.Hr.SchedulingPolicy"/>/
/// <see cref="Domain.Entities.Hr.WorkCalendar"/>, a scenario is a hypothetical planning draft nothing else's
/// historical calculation depends on, so there is no "revise" concept here. <see cref="Id"/>'s scope
/// (FacilityId/OrgUnitId) cannot be changed -- only its content.</summary>
public sealed record UpdateWorkforcePlanningScenarioCommand(
    Guid Id,
    string Name,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal AssumedAnnualAttritionRatePercent,
    int PlannedNetHeadcountChange,
    decimal? AssumedAverageAnnualSalary,
    string? Notes) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:workforce-planning:write";
}
