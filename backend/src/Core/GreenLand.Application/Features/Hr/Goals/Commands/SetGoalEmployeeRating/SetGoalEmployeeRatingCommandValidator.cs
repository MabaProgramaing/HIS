using FluentValidation;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Goals.Commands.SetGoalEmployeeRating;

public sealed class SetGoalEmployeeRatingCommandValidator : AbstractValidator<SetGoalEmployeeRatingCommand>
{
    public SetGoalEmployeeRatingCommandValidator()
    {
        RuleFor(x => x.Rating).InclusiveBetween(PerformanceReview.MinScore, PerformanceReview.MaxScore);
    }
}
