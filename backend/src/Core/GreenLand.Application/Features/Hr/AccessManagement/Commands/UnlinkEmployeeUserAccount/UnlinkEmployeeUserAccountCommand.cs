using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.AccessManagement.Commands.UnlinkEmployeeUserAccount;

public sealed record UnlinkEmployeeUserAccountCommand(Guid EmployeeId) : ICommand, IRequirePermission
{
    public string PermissionCode => "hr:access-management:write";
}
