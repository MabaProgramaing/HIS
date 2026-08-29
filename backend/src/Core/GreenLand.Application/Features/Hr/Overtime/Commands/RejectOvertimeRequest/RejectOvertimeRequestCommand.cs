using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Overtime.Commands.RejectOvertimeRequest;

public sealed record RejectOvertimeRequestCommand(Guid Id, Guid ApproverId, string? Comments)
    : ICommand<Result>, IRequirePermission, IRequireCallerAsApprover
{
    public string PermissionCode => "hr:overtime:write";
}
