using FluentValidation;

namespace GreenLand.Application.Features.Billing.Budgets.Commands.AddBudgetLine;

public sealed class AddBudgetLineCommandValidator : AbstractValidator<AddBudgetLineCommand>
{
    public AddBudgetLineCommandValidator()
    {
        RuleFor(x => x.BudgetId).NotEmpty();
        RuleFor(x => x.AccountId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.BudgetedAmount).GreaterThan(0);
    }
}
