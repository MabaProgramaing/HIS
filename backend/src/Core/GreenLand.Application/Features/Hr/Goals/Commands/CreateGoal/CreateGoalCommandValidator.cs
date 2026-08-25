using FluentValidation;

namespace GreenLand.Application.Features.Hr.Goals.Commands.CreateGoal;

public sealed class CreateGoalCommandValidator : AbstractValidator<CreateGoalCommand>
{
    public CreateGoalCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.CycleId).NotEmpty();
        RuleFor(x => x.Level).IsInEnum();
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Measurement).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Target).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Baseline).MaximumLength(1000);
        RuleFor(x => x.Weight).GreaterThan(0).LessThanOrEqualTo(100);
    }
}
