using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CompensationManagement.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Queries.ListCompensationChangeRequests;

public sealed record ListCompensationChangeRequestsQuery(Guid? EmployeeId, CompensationRequestStatus? Status, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<CompensationChangeRequestDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:compensation:read";
}
