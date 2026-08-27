using FluentValidation;

namespace GreenLand.Application.Features.Billing.PettyCash.Commands.ReplenishPettyCashFund;

public sealed class ReplenishPettyCashFundCommandValidator : AbstractValidator<ReplenishPettyCashFundCommand>
{
    public ReplenishPettyCashFundCommandValidator()
    {
        RuleFor(x => x.FundId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.SourceAccountId).NotEmpty();
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}
