using FluentValidation;

namespace GreenLand.Application.Features.Hr.Onboarding.Commands.SkipOnboardingTask;

public sealed class SkipOnboardingTaskCommandValidator : AbstractValidator<SkipOnboardingTaskCommand>
{
    public SkipOnboardingTaskCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(2000);
    }
}
