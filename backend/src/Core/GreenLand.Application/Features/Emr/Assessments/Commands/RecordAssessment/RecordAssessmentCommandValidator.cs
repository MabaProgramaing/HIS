using FluentValidation;

namespace GreenLand.Application.Features.Emr.Assessments.Commands.RecordAssessment;

public sealed class RecordAssessmentCommandValidator : AbstractValidator<RecordAssessmentCommand>
{
    public RecordAssessmentCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.AssessmentType).NotEmpty().When(x => x.AssessmentTypeItemId is null)
            .WithMessage("Either an assessment-type reference or an assessment type is required.");
        RuleFor(x => x.AssessmentType).MaximumLength(200);
        RuleFor(x => x.Findings).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Interpretation).MaximumLength(200);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
