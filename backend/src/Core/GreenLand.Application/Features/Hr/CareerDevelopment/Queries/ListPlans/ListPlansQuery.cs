using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CareerDevelopment.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Queries.ListPlans;

public sealed record ListPlansQuery(Guid? EmployeeId, CareerDevelopmentPlanStatus? Status, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<CareerDevelopmentPlanDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:career-development:read";
}
