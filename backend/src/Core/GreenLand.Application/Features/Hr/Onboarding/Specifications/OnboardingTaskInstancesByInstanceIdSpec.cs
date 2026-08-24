using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Onboarding.Specifications;

public sealed class OnboardingTaskInstancesByInstanceIdSpec : BaseSpecification<OnboardingTaskInstance>
{
    public OnboardingTaskInstancesByInstanceIdSpec(Guid instanceId) : base(t => t.InstanceId == instanceId)
    {
    }
}
