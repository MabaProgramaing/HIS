using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.ActivateSuccessionPlan;

public sealed record ActivateSuccessionPlanCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:succession-planning:write";
}
