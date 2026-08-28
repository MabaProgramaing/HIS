using FluentValidation;

namespace GreenLand.Application.Features.Billing.PettyCash.Commands.SettlePettyCashFund;

public sealed class SettlePettyCashFundCommandValidator : AbstractValidator<SettlePettyCashFundCommand>
{
    public SettlePettyCashFundCommandValidator()
    {
        RuleFor(x => x.FundId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.DestinationAccountId).NotEmpty();
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}
