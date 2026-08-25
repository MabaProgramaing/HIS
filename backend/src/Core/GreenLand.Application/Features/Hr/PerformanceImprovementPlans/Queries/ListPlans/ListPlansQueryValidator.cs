using FluentValidation;

namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Queries.ListPlans;

public sealed class ListPlansQueryValidator : AbstractValidator<ListPlansQuery>
{
    public ListPlansQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
