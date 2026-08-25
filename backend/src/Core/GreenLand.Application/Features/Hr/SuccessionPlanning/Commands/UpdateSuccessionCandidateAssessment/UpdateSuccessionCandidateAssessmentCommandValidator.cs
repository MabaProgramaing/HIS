using FluentValidation;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.UpdateSuccessionCandidateAssessment;

public sealed class UpdateSuccessionCandidateAssessmentCommandValidator : AbstractValidator<UpdateSuccessionCandidateAssessmentCommand>
{
    public UpdateSuccessionCandidateAssessmentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ReadinessLevel).IsInEnum();
        RuleFor(x => x.PotentialRating).IsInEnum();
        RuleFor(x => x.RetentionRisk).IsInEnum();
        RuleFor(x => x.DevelopmentNeeds).MaximumLength(2000);
    }
}
