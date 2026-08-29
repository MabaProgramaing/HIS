using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios.Commands.SetScenarioActive;

public sealed record SetWorkforcePlanningScenarioActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:workforce-planning:write";
}
