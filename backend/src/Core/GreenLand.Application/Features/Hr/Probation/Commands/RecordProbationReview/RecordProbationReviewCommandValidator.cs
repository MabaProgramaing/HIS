using FluentValidation;

namespace GreenLand.Application.Features.Hr.Probation.Commands.RecordProbationReview;

public sealed class RecordProbationReviewCommandValidator : AbstractValidator<RecordProbationReviewCommand>
{
    public RecordProbationReviewCommandValidator()
    {
        RuleFor(x => x.RecordId).NotEmpty();
        RuleFor(x => x.ReviewType).IsInEnum();
        RuleFor(x => x.ReviewerId).NotEmpty();
        RuleFor(x => x.Rating).InclusiveBetween(1, 5).When(x => x.Rating is not null);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Outcome).IsInEnum().When(x => x.Outcome is not null);
    }
}
