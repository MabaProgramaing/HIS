using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Requisitions.DTOs;

namespace GreenLand.Application.Features.Hr.Requisitions.Queries.ListRequisitionApprovals;

public sealed record ListRequisitionApprovalsQuery(Guid RequisitionId) : IQuery<Result<List<RequisitionApprovalDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:requisitions:read";
}
