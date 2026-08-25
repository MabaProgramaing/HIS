using FluentValidation;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.RecordExposureAssessment;

public sealed class RecordExposureAssessmentCommandValidator : AbstractValidator<RecordExposureAssessmentCommand>
{
    public RecordExposureAssessmentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.AssessmentNotes).MaximumLength(2000);
        RuleFor(x => x.ProphylaxisDetails).MaximumLength(2000);
    }
}
