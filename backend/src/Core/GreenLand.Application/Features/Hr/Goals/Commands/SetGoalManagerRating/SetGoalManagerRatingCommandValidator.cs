using FluentValidation;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Goals.Commands.SetGoalManagerRating;

public sealed class SetGoalManagerRatingCommandValidator : AbstractValidator<SetGoalManagerRatingCommand>
{
    public SetGoalManagerRatingCommandValidator()
    {
        RuleFor(x => x.Rating).InclusiveBetween(PerformanceReview.MinScore, PerformanceReview.MaxScore);
    }
}
