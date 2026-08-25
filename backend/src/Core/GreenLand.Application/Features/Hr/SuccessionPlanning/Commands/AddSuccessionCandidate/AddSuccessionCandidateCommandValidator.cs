using FluentValidation;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.AddSuccessionCandidate;

public sealed class AddSuccessionCandidateCommandValidator : AbstractValidator<AddSuccessionCandidateCommand>
{
    public AddSuccessionCandidateCommandValidator()
    {
        RuleFor(x => x.PlanId).NotEmpty();
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.ReadinessLevel).IsInEnum();
        RuleFor(x => x.PotentialRating).IsInEnum();
        RuleFor(x => x.RetentionRisk).IsInEnum();
        RuleFor(x => x.DevelopmentNeeds).MaximumLength(2000);
    }
}
