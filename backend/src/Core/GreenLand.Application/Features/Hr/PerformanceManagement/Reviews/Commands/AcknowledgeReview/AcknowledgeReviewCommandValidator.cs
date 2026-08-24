using FluentValidation;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.AcknowledgeReview;

public sealed class AcknowledgeReviewCommandValidator : AbstractValidator<AcknowledgeReviewCommand>
{
    public AcknowledgeReviewCommandValidator()
    {
        RuleFor(x => x.EmployeeComments).MaximumLength(2000);
    }
}
