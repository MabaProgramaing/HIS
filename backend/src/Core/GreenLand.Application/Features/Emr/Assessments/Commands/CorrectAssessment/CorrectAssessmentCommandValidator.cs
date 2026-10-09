using FluentValidation;

namespace GreenLand.Application.Features.Emr.Assessments.Commands.CorrectAssessment;

public sealed class CorrectAssessmentCommandValidator : AbstractValidator<CorrectAssessmentCommand>
{
    public CorrectAssessmentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ReasonItemId).NotEmpty();
        RuleFor(x => x.Findings).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Interpretation).MaximumLength(200);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class MarkAssessmentEnteredInErrorCommandValidator : AbstractValidator<MarkAssessmentEnteredInErrorCommand>
{
    public MarkAssessmentEnteredInErrorCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ReasonItemId).NotEmpty();
    }
}
