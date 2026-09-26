using FluentValidation;

namespace GreenLand.Application.Features.Billing.Accruals.Commands.CreateAccrual;

public sealed class CreateAccrualCommandValidator : AbstractValidator<CreateAccrualCommand>
{
    public CreateAccrualCommandValidator()
    {
        RuleFor(x => x.AccrualAccountId).NotEmpty();
        RuleFor(x => x.RecognitionAccountId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
    }
}
