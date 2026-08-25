using FluentValidation;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CompleteOffboardingHrReview;

public sealed class CompleteOffboardingHrReviewCommandValidator : AbstractValidator<CompleteOffboardingHrReviewCommand>
{
    public CompleteOffboardingHrReviewCommandValidator()
    {
        RuleFor(x => x.CaseId).NotEmpty();
    }
}
