using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Benefits.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Benefits.Queries.ListBenefitPlans;

public sealed record ListBenefitPlansQuery(BenefitPlanType? PlanType, bool? IsActive, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<BenefitPlanDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:benefits:read";
}
