using FluentValidation;

namespace GreenLand.Application.Features.Billing.Cheques.Commands.CancelCheque;

public sealed class CancelChequeCommandValidator : AbstractValidator<CancelChequeCommand>
{
    public CancelChequeCommandValidator()
    {
        RuleFor(x => x.ChequeId).NotEmpty();
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}
