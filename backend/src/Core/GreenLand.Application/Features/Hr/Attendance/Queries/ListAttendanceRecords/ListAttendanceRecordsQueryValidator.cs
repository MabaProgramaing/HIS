using FluentValidation;

namespace GreenLand.Application.Features.Hr.Attendance.Queries.ListAttendanceRecords;

public sealed class ListAttendanceRecordsQueryValidator : AbstractValidator<ListAttendanceRecordsQuery>
{
    public ListAttendanceRecordsQueryValidator()
    {
        RuleFor(x => x.DateTo).GreaterThanOrEqualTo(x => x.DateFrom);
    }
}
