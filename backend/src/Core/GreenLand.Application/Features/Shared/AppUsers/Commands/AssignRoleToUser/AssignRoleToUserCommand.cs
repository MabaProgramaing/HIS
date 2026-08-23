using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.AppUsers.Commands.AssignRoleToUser;

public sealed record AssignRoleToUserCommand(Guid AppUserId, string RoleName) : ICommand, IRequirePermission
{
    public string PermissionCode => "admin:roles:assign";
}
