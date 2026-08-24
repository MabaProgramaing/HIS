using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Privileges.Commands.SetClinicalPrivilegeActive;

public sealed record SetClinicalPrivilegeActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:privileges:write";
}
