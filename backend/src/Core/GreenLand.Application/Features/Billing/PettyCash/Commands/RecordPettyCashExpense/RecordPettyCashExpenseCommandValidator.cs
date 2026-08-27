using FluentValidation;

namespace GreenLand.Application.Features.Billing.PettyCash.Commands.RecordPettyCashExpense;

public sealed class RecordPettyCashExpenseCommandValidator : AbstractValidator<RecordPettyCashExpenseCommand>
{
    public RecordPettyCashExpenseCommandValidator()
    {
        RuleFor(x => x.FundId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.ExpenseAccountId).NotEmpty();
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}
