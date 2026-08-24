using FluentValidation;

namespace GreenLand.Application.Features.Hr.Credentials.Queries.ListCredentials;

public sealed class ListCredentialsQueryValidator : AbstractValidator<ListCredentialsQuery>
{
    public ListCredentialsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
