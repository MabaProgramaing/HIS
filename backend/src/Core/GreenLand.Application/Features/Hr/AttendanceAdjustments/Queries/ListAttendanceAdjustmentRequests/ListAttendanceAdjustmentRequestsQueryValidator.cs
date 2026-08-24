using FluentValidation;

namespace GreenLand.Application.Features.Hr.AttendanceAdjustments.Queries.ListAttendanceAdjustmentRequests;

public sealed class ListAttendanceAdjustmentRequestsQueryValidator : AbstractValidator<ListAttendanceAdjustmentRequestsQuery>
{
    public ListAttendanceAdjustmentRequestsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
