using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Onboarding.DTOs;

namespace GreenLand.Application.Features.Hr.Onboarding.Queries.GetOnboardingTemplateById;

public sealed record GetOnboardingTemplateByIdQuery(Guid Id) : IQuery<Result<OnboardingTemplateDto>>, IRequirePermission
{
    public string PermissionCode => "hr:onboarding:read";
}
