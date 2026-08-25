using FluentValidation;

namespace GreenLand.Application.Features.Hr.OccupationalHealth.Commands.CancelOccupationalHealthAssessment;

public sealed class CancelOccupationalHealthAssessmentCommandValidator : AbstractValidator<CancelOccupationalHealthAssessmentCommand>
{
    public CancelOccupationalHealthAssessmentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}
