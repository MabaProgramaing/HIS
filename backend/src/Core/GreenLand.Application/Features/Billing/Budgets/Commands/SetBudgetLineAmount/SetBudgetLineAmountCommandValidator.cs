using FluentValidation;

namespace GreenLand.Application.Features.Billing.Budgets.Commands.SetBudgetLineAmount;

public sealed class SetBudgetLineAmountCommandValidator : AbstractValidator<SetBudgetLineAmountCommand>
{
    public SetBudgetLineAmountCommandValidator()
    {
        RuleFor(x => x.BudgetId).NotEmpty();
        RuleFor(x => x.LineId).NotEmpty();
        RuleFor(x => x.BudgetedAmount).GreaterThan(0m);
    }
}
