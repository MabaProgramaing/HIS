using FluentValidation;

namespace GreenLand.Application.Features.Hr.CallBack.Commands.RecordCallBackAttendance;

public sealed class RecordCallBackAttendanceCommandValidator : AbstractValidator<RecordCallBackAttendanceCommand>
{
    public RecordCallBackAttendanceCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.WorkedHours).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Compensation).GreaterThanOrEqualTo(0).When(x => x.Compensation is not null);
    }
}
