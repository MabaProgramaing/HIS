using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.AppUsers.Commands.UpdateAppUser;

public sealed record UpdateAppUserCommand(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    string? PhoneNumber) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "admin:users:update";
}
