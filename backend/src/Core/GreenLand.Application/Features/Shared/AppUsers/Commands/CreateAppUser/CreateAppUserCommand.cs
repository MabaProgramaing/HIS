using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.AppUsers.Commands.CreateAppUser;

public sealed record CreateAppUserCommand(
    string Username,
    string Password,
    string FirstName,
    string LastName,
    string Email,
    string? PhoneNumber,
    IReadOnlyList<string>? RoleNames = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "admin:users:create";
}
