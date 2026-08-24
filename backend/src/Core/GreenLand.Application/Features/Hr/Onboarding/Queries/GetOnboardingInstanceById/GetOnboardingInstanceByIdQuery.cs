using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Onboarding.DTOs;

namespace GreenLand.Application.Features.Hr.Onboarding.Queries.GetOnboardingInstanceById;

public sealed record GetOnboardingInstanceByIdQuery(Guid Id) : IQuery<Result<OnboardingInstanceDto>>, IRequirePermission
{
    public string PermissionCode => "hr:onboarding:read";
}
