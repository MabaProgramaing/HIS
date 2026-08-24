using FluentValidation;

namespace GreenLand.Application.Features.Hr.Benefits.Queries.ListBenefitPlans;

public sealed class ListBenefitPlansQueryValidator : AbstractValidator<ListBenefitPlansQuery>
{
    public ListBenefitPlansQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
