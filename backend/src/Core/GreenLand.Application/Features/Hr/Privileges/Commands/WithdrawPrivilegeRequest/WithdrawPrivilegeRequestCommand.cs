using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Privileges.Commands.WithdrawPrivilegeRequest;

public sealed record WithdrawPrivilegeRequestCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:privileges:write";
}
