using FluentValidation;

namespace GreenLand.Application.Features.Billing.PrepaidSchedules.Commands.CreatePrepaidSchedule;

public sealed class CreatePrepaidScheduleCommandValidator : AbstractValidator<CreatePrepaidScheduleCommand>
{
    public CreatePrepaidScheduleCommandValidator()
    {
        RuleFor(x => x.PrepaidAccountId).NotEmpty();
        RuleFor(x => x.RecognitionAccountId).NotEmpty();
        RuleFor(x => x.Lines).Must(lines => lines.Count > 0).WithMessage("At least one schedule line is required.");
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.FiscalPeriodId).NotEmpty();
            line.RuleFor(l => l.Amount).GreaterThan(0);
        });
    }
}
