using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.AppUsers.Commands.RemoveRoleFromUser;

public sealed record RemoveRoleFromUserCommand(Guid AppUserId, Guid RoleId) : ICommand, IRequirePermission
{
    public string PermissionCode => "admin:roles:assign";
}
