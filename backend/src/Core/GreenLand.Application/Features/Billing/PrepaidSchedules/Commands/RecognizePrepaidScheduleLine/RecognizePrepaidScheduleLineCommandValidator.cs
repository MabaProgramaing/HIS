using FluentValidation;

namespace GreenLand.Application.Features.Billing.PrepaidSchedules.Commands.RecognizePrepaidScheduleLine;

public sealed class RecognizePrepaidScheduleLineCommandValidator : AbstractValidator<RecognizePrepaidScheduleLineCommand>
{
    public RecognizePrepaidScheduleLineCommandValidator()
    {
        RuleFor(x => x.PrepaidScheduleId).NotEmpty();
        RuleFor(x => x.LineId).NotEmpty();
    }
}
