using FluentValidation;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CompleteOffboardingClearanceStage;

public sealed class CompleteOffboardingClearanceStageCommandValidator : AbstractValidator<CompleteOffboardingClearanceStageCommand>
{
    public CompleteOffboardingClearanceStageCommandValidator()
    {
        RuleFor(x => x.CaseId).NotEmpty();
    }
}
