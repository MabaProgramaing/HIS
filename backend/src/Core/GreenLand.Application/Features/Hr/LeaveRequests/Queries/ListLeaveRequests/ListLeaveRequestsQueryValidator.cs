using FluentValidation;

namespace GreenLand.Application.Features.Hr.LeaveRequests.Queries.ListLeaveRequests;

public sealed class ListLeaveRequestsQueryValidator : AbstractValidator<ListLeaveRequestsQuery>
{
    public ListLeaveRequestsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
