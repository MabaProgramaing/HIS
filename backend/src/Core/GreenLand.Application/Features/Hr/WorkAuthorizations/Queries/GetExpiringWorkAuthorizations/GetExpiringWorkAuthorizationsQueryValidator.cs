using FluentValidation;

namespace GreenLand.Application.Features.Hr.WorkAuthorizations.Queries.GetExpiringWorkAuthorizations;

public sealed class GetExpiringWorkAuthorizationsQueryValidator : AbstractValidator<GetExpiringWorkAuthorizationsQuery>
{
    public GetExpiringWorkAuthorizationsQueryValidator()
    {
        RuleFor(x => x.DaysAhead).GreaterThan(0);
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
