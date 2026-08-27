using FluentValidation;

namespace GreenLand.Application.Features.Hr.Onboarding.Commands.CompleteOnboardingTask;

public sealed class CompleteOnboardingTaskCommandValidator : AbstractValidator<CompleteOnboardingTaskCommand>
{
    public CompleteOnboardingTaskCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.EvidenceNote).MaximumLength(2000);

        When(x => x.ProvisionUserAccount, () =>
        {
            RuleFor(x => x.UserAccountUsername).NotEmpty().MaximumLength(100);
            RuleFor(x => x.UserAccountPassword).NotEmpty().MinimumLength(8);
        });
    }
}
