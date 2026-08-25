using FluentValidation;

namespace GreenLand.Application.Features.Hr.Offboarding.Queries.ListOffboardingCases;

public sealed class ListOffboardingCasesQueryValidator : AbstractValidator<ListOffboardingCasesQuery>
{
    public ListOffboardingCasesQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
