using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.SchedulingPolicies.Commands.SetSchedulingPolicyActive;

public sealed record SetSchedulingPolicyActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:scheduling-policies:write";
}
