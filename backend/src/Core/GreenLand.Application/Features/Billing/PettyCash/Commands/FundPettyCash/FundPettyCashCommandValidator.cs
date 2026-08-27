using FluentValidation;

namespace GreenLand.Application.Features.Billing.PettyCash.Commands.FundPettyCash;

public sealed class FundPettyCashCommandValidator : AbstractValidator<FundPettyCashCommand>
{
    public FundPettyCashCommandValidator()
    {
        RuleFor(x => x.FundId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.SourceAccountId).NotEmpty();
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}
