using FluentValidation;

namespace GreenLand.Application.Features.Emr.WoundAssessments.Commands.RecordWoundAssessment;

public sealed class RecordWoundAssessmentCommandValidator : AbstractValidator<RecordWoundAssessmentCommand>
{
    public RecordWoundAssessmentCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.Location).NotEmpty().MaximumLength(300);
        RuleFor(x => x.WoundType).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Laterality).IsInEnum();
        RuleFor(x => x.Pain).InclusiveBetween(0, 10).When(x => x.Pain is not null);
    }
}
