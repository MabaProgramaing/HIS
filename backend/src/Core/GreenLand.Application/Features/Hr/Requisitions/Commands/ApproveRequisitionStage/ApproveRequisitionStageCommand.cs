using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Requisitions.Commands.ApproveRequisitionStage;

public sealed record ApproveRequisitionStageCommand(Guid RequisitionId, Guid ApproverId, string? Comments)
    : ICommand<Result>, IRequirePermission, IRequireCallerAsApprover
{
    public string PermissionCode => "hr:requisitions:write";
}
