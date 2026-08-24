using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Onboarding.Specifications;

public sealed class OnboardingTemplateTasksByTemplateIdSpec : BaseSpecification<OnboardingTemplateTask>
{
    public OnboardingTemplateTasksByTemplateIdSpec(Guid templateId) : base(t => t.TemplateId == templateId)
    {
    }
}
