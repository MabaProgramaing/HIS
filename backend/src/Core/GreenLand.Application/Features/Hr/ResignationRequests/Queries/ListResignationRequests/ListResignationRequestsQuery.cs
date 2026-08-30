using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ResignationRequests.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.ResignationRequests.Queries.ListResignationRequests;

public sealed record ListResignationRequestsQuery(Guid? EmployeeId, ResignationRequestStatus? Status)
    : IQuery<Result<IReadOnlyList<ResignationRequestDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:resignation-requests:read";
}
