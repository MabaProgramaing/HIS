using FluentValidation;

namespace GreenLand.Application.Features.Hr.Onboarding.Queries.ListOnboardingTemplates;

public sealed class ListOnboardingTemplatesQueryValidator : AbstractValidator<ListOnboardingTemplatesQuery>
{
    public ListOnboardingTemplatesQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
