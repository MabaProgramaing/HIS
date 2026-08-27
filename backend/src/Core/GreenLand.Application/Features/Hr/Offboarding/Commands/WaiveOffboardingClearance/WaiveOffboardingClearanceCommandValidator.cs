using FluentValidation;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.WaiveOffboardingClearance;

public sealed class WaiveOffboardingClearanceCommandValidator : AbstractValidator<WaiveOffboardingClearanceCommand>
{
    public WaiveOffboardingClearanceCommandValidator()
    {
        RuleFor(x => x.ClearanceId).NotEmpty();
        RuleFor(x => x.WaivedBy).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}
