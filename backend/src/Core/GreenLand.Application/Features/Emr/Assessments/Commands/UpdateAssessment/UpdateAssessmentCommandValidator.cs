using FluentValidation;

namespace GreenLand.Application.Features.Emr.Assessments.Commands.UpdateAssessment;

public sealed class UpdateAssessmentCommandValidator : AbstractValidator<UpdateAssessmentCommand>
{
    public UpdateAssessmentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Findings).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Interpretation).MaximumLength(200);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
