using FluentValidation;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.SubmitSelfAssessment;

public sealed class SubmitSelfAssessmentCommandValidator : AbstractValidator<SubmitSelfAssessmentCommand>
{
    public SubmitSelfAssessmentCommandValidator()
    {
        RuleFor(x => x.SelfGoalsScore).InclusiveBetween(PerformanceReview.MinScore, PerformanceReview.MaxScore);
        RuleFor(x => x.SelfCompetenciesScore).InclusiveBetween(PerformanceReview.MinScore, PerformanceReview.MaxScore);
        RuleFor(x => x.SelfBehaviorScore).InclusiveBetween(PerformanceReview.MinScore, PerformanceReview.MaxScore);
        RuleFor(x => x.SelfAttendanceScore).InclusiveBetween(PerformanceReview.MinScore, PerformanceReview.MaxScore);
        RuleFor(x => x.SelfComments).MaximumLength(2000);
    }
}
