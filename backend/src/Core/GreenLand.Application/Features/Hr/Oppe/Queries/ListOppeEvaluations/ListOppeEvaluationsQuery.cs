using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Oppe.DTOs;

namespace GreenLand.Application.Features.Hr.Oppe.Queries.ListOppeEvaluations;

public sealed record ListOppeEvaluationsQuery(Guid? EmployeeId = null, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<OppeEvaluationDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:oppe:read";
}
