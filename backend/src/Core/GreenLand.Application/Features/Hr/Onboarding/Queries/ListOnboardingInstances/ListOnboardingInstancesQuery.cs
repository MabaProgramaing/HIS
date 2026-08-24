using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Onboarding.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Onboarding.Queries.ListOnboardingInstances;

public sealed record ListOnboardingInstancesQuery(
    Guid? EmployeeId = null,
    OnboardingInstanceStatus? Status = null,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<OnboardingInstanceSummaryDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:onboarding:read";
}
