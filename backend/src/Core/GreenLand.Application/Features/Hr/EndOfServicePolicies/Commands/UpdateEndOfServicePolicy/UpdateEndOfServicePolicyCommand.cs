using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.EndOfServicePolicies.Commands.UpdateEndOfServicePolicy;

public sealed record UpdateEndOfServicePolicyCommand(Guid Id, decimal DaysPerYear) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:end-of-service-policies:write";
}
