using FluentValidation;

namespace GreenLand.Application.Features.Hr.Committees.Commands.RecordMeetingAttendance;

public sealed class RecordMeetingAttendanceCommandValidator : AbstractValidator<RecordMeetingAttendanceCommand>
{
    public RecordMeetingAttendanceCommandValidator()
    {
        RuleFor(x => x.CommitteeMeetingId).NotEmpty();
        RuleFor(x => x.EmployeeIds).NotEmpty();
    }
}
