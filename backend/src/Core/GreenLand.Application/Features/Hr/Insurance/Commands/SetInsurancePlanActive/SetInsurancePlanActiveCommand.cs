using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.SetInsurancePlanActive;

public sealed record SetInsurancePlanActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:insurance:write";
}
