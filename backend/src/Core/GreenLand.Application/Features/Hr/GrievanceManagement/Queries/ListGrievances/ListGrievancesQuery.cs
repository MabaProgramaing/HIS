using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.GrievanceManagement.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Queries.ListGrievances;

public sealed record ListGrievancesQuery(
    Guid? EmployeeId,
    GrievanceStatus? Status,
    GrievanceCategory? Category,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<GrievanceDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:grievances:read";
}
