using FluentValidation;

namespace GreenLand.Application.Features.Billing.Cheques.Commands.DepositIncomingCheque;

public sealed class DepositIncomingChequeCommandValidator : AbstractValidator<DepositIncomingChequeCommand>
{
    public DepositIncomingChequeCommandValidator()
    {
        RuleFor(x => x.ChequeId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
    }
}
