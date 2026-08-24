using FluentValidation;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.RecordReviewScores;

public sealed class RecordReviewScoresCommandValidator : AbstractValidator<RecordReviewScoresCommand>
{
    public RecordReviewScoresCommandValidator()
    {
        RuleFor(x => x.GoalsScore).InclusiveBetween(PerformanceReview.MinScore, PerformanceReview.MaxScore);
        RuleFor(x => x.CompetenciesScore).InclusiveBetween(PerformanceReview.MinScore, PerformanceReview.MaxScore);
        RuleFor(x => x.BehaviorScore).InclusiveBetween(PerformanceReview.MinScore, PerformanceReview.MaxScore);
        RuleFor(x => x.AttendanceScore).InclusiveBetween(PerformanceReview.MinScore, PerformanceReview.MaxScore);
        RuleFor(x => x.ManagerComments).MaximumLength(2000);
    }
}
