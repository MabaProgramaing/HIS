using FluentValidation;

namespace GreenLand.Application.Features.Hr.Shifts.Commands.UpdateShift;

public sealed class UpdateShiftCommandValidator : AbstractValidator<UpdateShiftCommand>
{
    public UpdateShiftCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.BreakMinutes).GreaterThanOrEqualTo(0);
        RuleFor(x => x.GracePeriodMinutes).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MinimumHours).GreaterThan(0);
        RuleFor(x => x.MaximumHours).GreaterThanOrEqualTo(x => x.MinimumHours);
    }
}
