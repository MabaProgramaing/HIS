using FluentValidation;

namespace GreenLand.Application.Features.Hr.RawAttendance.Commands.RecordManualPunch;

public sealed class RecordManualPunchCommandValidator : AbstractValidator<RecordManualPunchCommand>
{
    public RecordManualPunchCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.PunchType).IsInEnum();
        RuleFor(x => x.Source).IsInEnum();
        RuleFor(x => x.Location).MaximumLength(200);
    }
}
