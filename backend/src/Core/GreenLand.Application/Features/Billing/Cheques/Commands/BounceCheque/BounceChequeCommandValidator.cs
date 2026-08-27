using FluentValidation;

namespace GreenLand.Application.Features.Billing.Cheques.Commands.BounceCheque;

public sealed class BounceChequeCommandValidator : AbstractValidator<BounceChequeCommand>
{
    public BounceChequeCommandValidator()
    {
        RuleFor(x => x.ChequeId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}
