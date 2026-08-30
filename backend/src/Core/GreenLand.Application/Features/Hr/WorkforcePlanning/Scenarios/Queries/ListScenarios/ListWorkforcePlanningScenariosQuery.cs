using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios.DTOs;

namespace GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios.Queries.ListScenarios;

public sealed record ListWorkforcePlanningScenariosQuery(bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<WorkforcePlanningScenarioDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:workforce-planning:read";
}
