using FluentValidation;

namespace GreenLand.Application.Features.Hr.Goals.Queries.ListGoals;

public sealed class ListGoalsQueryValidator : AbstractValidator<ListGoalsQuery>
{
    public ListGoalsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
