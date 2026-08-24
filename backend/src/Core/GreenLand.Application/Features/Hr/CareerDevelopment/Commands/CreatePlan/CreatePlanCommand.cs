using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Commands.CreatePlan;

public sealed record CreatePlanCommand(
    Guid EmployeeId,
    string CareerGoal,
    Guid? TargetPositionId,
    string? Notes) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:career-development:write";
}
