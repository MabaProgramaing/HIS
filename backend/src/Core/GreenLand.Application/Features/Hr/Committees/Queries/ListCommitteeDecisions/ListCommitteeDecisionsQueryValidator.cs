using FluentValidation;

namespace GreenLand.Application.Features.Hr.Committees.Queries.ListCommitteeDecisions;

public sealed class ListCommitteeDecisionsQueryValidator : AbstractValidator<ListCommitteeDecisionsQuery>
{
    public ListCommitteeDecisionsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
