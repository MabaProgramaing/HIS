using FluentValidation;

namespace GreenLand.Application.Features.Hr.Interviews.Commands.SubmitScorecard;

public sealed class SubmitScorecardCommandValidator : AbstractValidator<SubmitScorecardCommand>
{
    public SubmitScorecardCommandValidator()
    {
        RuleFor(x => x.InterviewId).NotEmpty();
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.TechnicalScore).InclusiveBetween(0, 100).When(x => x.TechnicalScore is not null);
        RuleFor(x => x.BehavioralScore).InclusiveBetween(0, 100).When(x => x.BehavioralScore is not null);
        RuleFor(x => x.ClinicalScore).InclusiveBetween(0, 100).When(x => x.ClinicalScore is not null);
        RuleFor(x => x.OverallScore).InclusiveBetween(0, 100).When(x => x.OverallScore is not null);
        RuleFor(x => x.Comments).MaximumLength(2000);
        RuleFor(x => x.Recommendation).IsInEnum();
    }
}
