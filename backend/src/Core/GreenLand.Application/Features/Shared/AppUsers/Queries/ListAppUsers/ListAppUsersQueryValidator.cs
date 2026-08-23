using FluentValidation;

namespace GreenLand.Application.Features.Shared.AppUsers.Queries.ListAppUsers;

public sealed class ListAppUsersQueryValidator : AbstractValidator<ListAppUsersQuery>
{
    public ListAppUsersQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
