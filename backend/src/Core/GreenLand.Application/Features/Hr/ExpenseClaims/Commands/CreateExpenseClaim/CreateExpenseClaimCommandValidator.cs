using FluentValidation;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Commands.CreateExpenseClaim;

public sealed class CreateExpenseClaimCommandValidator : AbstractValidator<CreateExpenseClaimCommand>
{
    public CreateExpenseClaimCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.ClaimNumber).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
    }
}
