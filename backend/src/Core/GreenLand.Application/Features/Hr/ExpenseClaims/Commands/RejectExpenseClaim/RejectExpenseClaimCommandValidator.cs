using FluentValidation;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Commands.RejectExpenseClaim;

public sealed class RejectExpenseClaimCommandValidator : AbstractValidator<RejectExpenseClaimCommand>
{
    public RejectExpenseClaimCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ApproverId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}
