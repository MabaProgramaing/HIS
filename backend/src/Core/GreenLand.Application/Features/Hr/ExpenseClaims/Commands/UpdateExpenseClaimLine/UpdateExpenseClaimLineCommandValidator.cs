using FluentValidation;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Commands.UpdateExpenseClaimLine;

public sealed class UpdateExpenseClaimLineCommandValidator : AbstractValidator<UpdateExpenseClaimLineCommand>
{
    public UpdateExpenseClaimLineCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}
