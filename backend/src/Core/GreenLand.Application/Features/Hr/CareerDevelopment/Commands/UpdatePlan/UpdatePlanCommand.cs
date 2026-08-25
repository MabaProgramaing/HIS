using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Commands.UpdatePlan;

public sealed record UpdatePlanCommand(
    Guid Id,
    string CareerGoal,
    Guid? TargetPositionId,
    string? Notes) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:career-development:write";
}
