using FluentValidation;

namespace GreenLand.Application.Features.Hr.WorkAuthorizations.Queries.ListWorkAuthorizations;

public sealed class ListWorkAuthorizationsQueryValidator : AbstractValidator<ListWorkAuthorizationsQuery>
{
    public ListWorkAuthorizationsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
