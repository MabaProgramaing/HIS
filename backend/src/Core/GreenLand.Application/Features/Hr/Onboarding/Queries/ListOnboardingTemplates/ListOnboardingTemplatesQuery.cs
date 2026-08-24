using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Onboarding.DTOs;

namespace GreenLand.Application.Features.Hr.Onboarding.Queries.ListOnboardingTemplates;

public sealed record ListOnboardingTemplatesQuery(bool IncludeInactive = false, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<OnboardingTemplateSummaryDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:onboarding:read";
}
