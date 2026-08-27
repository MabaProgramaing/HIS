using FluentValidation;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.StartOffboardingClearance;

public sealed class StartOffboardingClearanceCommandValidator : AbstractValidator<StartOffboardingClearanceCommand>
{
    public StartOffboardingClearanceCommandValidator()
    {
        RuleFor(x => x.CaseId).NotEmpty();
    }
}
