using FluentValidation;

namespace GreenLand.Application.Features.Hr.OccupationalHealth.Commands.CompleteOccupationalHealthAssessment;

public sealed class CompleteOccupationalHealthAssessmentCommandValidator : AbstractValidator<CompleteOccupationalHealthAssessmentCommand>
{
    public CompleteOccupationalHealthAssessmentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.FitnessStatus).IsInEnum();
        RuleFor(x => x.ConductedBy).NotEmpty().MaximumLength(256);
        RuleFor(x => x.RestrictionDetails).MaximumLength(2000);
    }
}
