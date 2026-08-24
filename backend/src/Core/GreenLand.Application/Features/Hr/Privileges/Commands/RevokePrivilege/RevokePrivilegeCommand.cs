using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Privileges.Commands.RevokePrivilege;

public sealed record RevokePrivilegeCommand(Guid Id, DateOnly RevokedOn) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:privileges:write";
}
