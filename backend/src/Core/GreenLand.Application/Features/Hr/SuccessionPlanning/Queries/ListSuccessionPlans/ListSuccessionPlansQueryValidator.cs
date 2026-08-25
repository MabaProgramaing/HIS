using FluentValidation;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Queries.ListSuccessionPlans;

public sealed class ListSuccessionPlansQueryValidator : AbstractValidator<ListSuccessionPlansQuery>
{
    public ListSuccessionPlansQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
