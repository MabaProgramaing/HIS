using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Commands.CancelPlan;

public sealed record CancelPlanCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:career-development:write";
}
