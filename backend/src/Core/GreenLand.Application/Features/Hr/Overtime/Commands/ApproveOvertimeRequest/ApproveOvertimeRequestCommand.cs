using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Overtime.Commands.ApproveOvertimeRequest;

public sealed record ApproveOvertimeRequestCommand(Guid Id, Guid ApproverId, string? Comments)
    : ICommand<Result>, IRequirePermission, IRequireCallerAsApprover
{
    public string PermissionCode => "hr:overtime:write";
}
