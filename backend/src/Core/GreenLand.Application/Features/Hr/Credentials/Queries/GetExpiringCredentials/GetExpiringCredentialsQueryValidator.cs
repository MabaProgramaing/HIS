using FluentValidation;

namespace GreenLand.Application.Features.Hr.Credentials.Queries.GetExpiringCredentials;

public sealed class GetExpiringCredentialsQueryValidator : AbstractValidator<GetExpiringCredentialsQuery>
{
    public GetExpiringCredentialsQueryValidator()
    {
        RuleFor(x => x.DaysAhead).GreaterThan(0);
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
