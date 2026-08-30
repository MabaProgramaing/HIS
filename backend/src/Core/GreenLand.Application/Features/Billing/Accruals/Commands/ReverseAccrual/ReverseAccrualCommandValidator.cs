using FluentValidation;

namespace GreenLand.Application.Features.Billing.Accruals.Commands.ReverseAccrual;

public sealed class ReverseAccrualCommandValidator : AbstractValidator<ReverseAccrualCommand>
{
    public ReverseAccrualCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
    }
}
