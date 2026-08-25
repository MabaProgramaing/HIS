using FluentValidation;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CompleteOffboardingClearance;

public sealed class CompleteOffboardingClearanceCommandValidator : AbstractValidator<CompleteOffboardingClearanceCommand>
{
    public CompleteOffboardingClearanceCommandValidator()
    {
        RuleFor(x => x.ClearanceId).NotEmpty();
        RuleFor(x => x.CompletedBy).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
