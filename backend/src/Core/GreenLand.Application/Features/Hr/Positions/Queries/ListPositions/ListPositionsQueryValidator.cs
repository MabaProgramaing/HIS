using FluentValidation;

namespace GreenLand.Application.Features.Hr.Positions.Queries.ListPositions;

public sealed class ListPositionsQueryValidator : AbstractValidator<ListPositionsQuery>
{
    public ListPositionsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
