using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.HrRequestTypes.Commands.SetHrRequestTypeActive;

public sealed record SetHrRequestTypeActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:request-types:write";
}
