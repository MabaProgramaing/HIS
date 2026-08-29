using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios.Commands.CreateScenario;

public sealed record CreateWorkforcePlanningScenarioCommand(
    string Name,
    Guid? FacilityId,
    Guid? OrgUnitId,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal AssumedAnnualAttritionRatePercent,
    int PlannedNetHeadcountChange,
    decimal? AssumedAverageAnnualSalary,
    string? Notes) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:workforce-planning:write";
}
