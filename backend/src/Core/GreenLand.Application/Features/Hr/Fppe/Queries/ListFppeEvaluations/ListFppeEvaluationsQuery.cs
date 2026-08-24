using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Fppe.DTOs;

namespace GreenLand.Application.Features.Hr.Fppe.Queries.ListFppeEvaluations;

public sealed record ListFppeEvaluationsQuery(Guid? EmployeeId = null, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<FppeEvaluationDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:fppe:read";
}
