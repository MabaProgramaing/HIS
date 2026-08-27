using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.AccessManagement.Commands.LinkEmployeeUserAccount;

public sealed record LinkEmployeeUserAccountCommand(Guid EmployeeId, Guid UserId) : ICommand, IRequirePermission
{
    public string PermissionCode => "hr:access-management:write";
}
