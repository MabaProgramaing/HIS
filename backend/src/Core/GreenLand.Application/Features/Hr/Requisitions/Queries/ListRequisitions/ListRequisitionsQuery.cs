using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Requisitions.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Requisitions.Queries.ListRequisitions;

public sealed record ListRequisitionsQuery(
    RequisitionStatus? Status = null,
    Guid? HiringManagerId = null,
    Guid? RecruiterId = null,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<RequisitionDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:requisitions:read";
}
