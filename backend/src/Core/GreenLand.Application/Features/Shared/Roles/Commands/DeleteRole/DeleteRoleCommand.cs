using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.Roles.Commands.DeleteRole;

public sealed record DeleteRoleCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "admin:roles:delete";
}
