using FluentValidation;

namespace GreenLand.Application.Features.Hr.Committees.Queries.ListCommitteeMeetings;

public sealed class ListCommitteeMeetingsQueryValidator : AbstractValidator<ListCommitteeMeetingsQuery>
{
    public ListCommitteeMeetingsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
