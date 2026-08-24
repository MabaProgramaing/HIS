using FluentValidation;

namespace GreenLand.Application.Features.Hr.Onboarding.Queries.ListOnboardingInstances;

public sealed class ListOnboardingInstancesQueryValidator : AbstractValidator<ListOnboardingInstancesQuery>
{
    public ListOnboardingInstancesQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
