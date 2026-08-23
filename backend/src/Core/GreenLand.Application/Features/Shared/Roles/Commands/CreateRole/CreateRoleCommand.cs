using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.Roles.Commands.CreateRole;

public sealed record CreateRoleCommand(
    string Name,
    string Description,
    IReadOnlyList<string> PermissionCodes) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "admin:roles:create";
}
