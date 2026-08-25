using FluentValidation;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Commands.CreatePlan;

public sealed class CreatePlanCommandValidator : AbstractValidator<CreatePlanCommand>
{
    public CreatePlanCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.CareerGoal).NotEmpty().MaximumLength(500);
        RuleFor(x => x.TargetPositionId).NotEmpty().When(x => x.TargetPositionId is not null);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
