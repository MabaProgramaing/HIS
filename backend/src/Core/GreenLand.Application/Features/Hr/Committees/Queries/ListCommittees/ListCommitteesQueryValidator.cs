using FluentValidation;

namespace GreenLand.Application.Features.Hr.Committees.Queries.ListCommittees;

public sealed class ListCommitteesQueryValidator : AbstractValidator<ListCommitteesQuery>
{
    public ListCommitteesQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
