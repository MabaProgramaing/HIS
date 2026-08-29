using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Privileges.Commands.RejectPrivilegeRequest;

public sealed record RejectPrivilegeRequestCommand(Guid PrivilegeRequestId, Guid ApproverId, string? Comments)
    : ICommand<Result>, IRequirePermission, IRequireCallerAsApprover
{
    public string PermissionCode => "hr:privileges:write";
}
