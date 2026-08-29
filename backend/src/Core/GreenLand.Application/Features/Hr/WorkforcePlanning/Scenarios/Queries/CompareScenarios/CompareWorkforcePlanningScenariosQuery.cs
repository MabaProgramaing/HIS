using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios.DTOs;

namespace GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios.Queries.CompareScenarios;

public sealed record CompareWorkforcePlanningScenariosQuery(IReadOnlyList<Guid> ScenarioIds)
    : IQuery<Result<IReadOnlyList<WorkforcePlanningScenarioComparisonDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:workforce-planning:read";
}
