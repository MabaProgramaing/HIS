using FluentValidation;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Queries.ListCompensationChangeRequests;

public sealed class ListCompensationChangeRequestsQueryValidator : AbstractValidator<ListCompensationChangeRequestsQuery>
{
    public ListCompensationChangeRequestsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
