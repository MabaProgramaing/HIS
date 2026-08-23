using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.Roles.Commands.UpdateRole;

public sealed record UpdateRoleCommand(
    Guid Id,
    string Name,
    string Description,
    IReadOnlyList<string> PermissionCodes) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "admin:roles:update";
}
