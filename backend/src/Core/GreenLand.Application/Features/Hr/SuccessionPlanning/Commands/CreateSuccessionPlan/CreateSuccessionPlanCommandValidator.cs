using FluentValidation;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.CreateSuccessionPlan;

public sealed class CreateSuccessionPlanCommandValidator : AbstractValidator<CreateSuccessionPlanCommand>
{
    public CreateSuccessionPlanCommandValidator()
    {
        RuleFor(x => x.PositionId).NotEmpty();
        RuleFor(x => x.CurrentHolderEmployeeId).NotEmpty().When(x => x.CurrentHolderEmployeeId is not null);
        RuleFor(x => x.RiskOfVacancy).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
