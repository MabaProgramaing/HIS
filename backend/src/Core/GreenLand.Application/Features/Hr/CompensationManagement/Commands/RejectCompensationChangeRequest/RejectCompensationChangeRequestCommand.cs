using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.RejectCompensationChangeRequest;

public sealed record RejectCompensationChangeRequestCommand(Guid Id, Guid ApproverId, string Reason)
    : ICommand<Result>, IRequirePermission, IRequireCallerAsApprover
{
    public string PermissionCode => "hr:compensation:write";
}
