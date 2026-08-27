using FluentValidation;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.AcknowledgeOffboardingCaseByManager;

public sealed class AcknowledgeOffboardingCaseByManagerCommandValidator : AbstractValidator<AcknowledgeOffboardingCaseByManagerCommand>
{
    public AcknowledgeOffboardingCaseByManagerCommandValidator()
    {
        RuleFor(x => x.CaseId).NotEmpty();
    }
}
