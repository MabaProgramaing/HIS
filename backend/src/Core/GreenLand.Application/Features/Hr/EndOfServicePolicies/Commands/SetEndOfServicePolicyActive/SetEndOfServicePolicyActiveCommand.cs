using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.EndOfServicePolicies.Commands.SetEndOfServicePolicyActive;

public sealed record SetEndOfServicePolicyActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:end-of-service-policies:write";
}
