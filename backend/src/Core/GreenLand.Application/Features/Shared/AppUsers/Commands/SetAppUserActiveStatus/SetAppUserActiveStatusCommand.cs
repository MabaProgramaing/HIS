using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.AppUsers.Commands.SetAppUserActiveStatus;

public sealed record SetAppUserActiveStatusCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "admin:users:update";
}
