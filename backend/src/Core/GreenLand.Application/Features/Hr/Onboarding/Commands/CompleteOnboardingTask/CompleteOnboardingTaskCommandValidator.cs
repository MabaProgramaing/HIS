using FluentValidation;

namespace GreenLand.Application.Features.Hr.Onboarding.Commands.CompleteOnboardingTask;

public sealed class CompleteOnboardingTaskCommandValidator : AbstractValidator<CompleteOnboardingTaskCommand>
{
    public CompleteOnboardingTaskCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.EvidenceNote).MaximumLength(2000);
    }
}
