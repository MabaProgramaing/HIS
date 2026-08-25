using FluentValidation;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Commands.UpdatePlan;

public sealed class UpdatePlanCommandValidator : AbstractValidator<UpdatePlanCommand>
{
    public UpdatePlanCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.CareerGoal).NotEmpty().MaximumLength(500);
        RuleFor(x => x.TargetPositionId).NotEmpty().When(x => x.TargetPositionId is not null);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
