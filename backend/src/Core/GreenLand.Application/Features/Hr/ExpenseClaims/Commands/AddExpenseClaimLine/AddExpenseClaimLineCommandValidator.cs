using FluentValidation;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Commands.AddExpenseClaimLine;

public sealed class AddExpenseClaimLineCommandValidator : AbstractValidator<AddExpenseClaimLineCommand>
{
    public AddExpenseClaimLineCommandValidator()
    {
        RuleFor(x => x.ExpenseClaimId).NotEmpty();
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}
