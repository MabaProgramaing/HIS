using FluentValidation;

namespace GreenLand.Application.Features.Hr.Attendance.Commands.RecalculateAttendance;

public sealed class RecalculateAttendanceCommandValidator : AbstractValidator<RecalculateAttendanceCommand>
{
    public RecalculateAttendanceCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.DateTo).GreaterThanOrEqualTo(x => x.DateFrom);
        RuleFor(x => x).Must(x => x.DateTo.DayNumber - x.DateFrom.DayNumber <= 366)
            .WithMessage("The date range cannot span more than a year.");
    }
}
