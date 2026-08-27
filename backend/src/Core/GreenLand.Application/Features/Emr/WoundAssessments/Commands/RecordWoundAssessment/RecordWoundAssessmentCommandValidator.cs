using FluentValidation;

namespace GreenLand.Application.Features.Emr.WoundAssessments.Commands.RecordWoundAssessment;

public sealed class RecordWoundAssessmentCommandValidator : AbstractValidator<RecordWoundAssessmentCommand>
{
    public RecordWoundAssessmentCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.Location).NotEmpty().MaximumLength(300);
        RuleFor(x => x.WoundType).NotEmpty().When(x => x.WoundTypeItemId is null)
            .WithMessage("Either a wound-type reference or a wound type is required.");
        RuleFor(x => x.WoundType).MaximumLength(200);
        RuleFor(x => x.Laterality).IsInEnum();
        RuleFor(x => x.Pain).InclusiveBetween(0, 10).When(x => x.Pain is not null);
    }
}
