using FluentValidation;

namespace GreenLand.Application.Features.Billing.CurrencyRevaluation.Commands.RunCurrencyRevaluation;

public sealed class RunCurrencyRevaluationCommandValidator : AbstractValidator<RunCurrencyRevaluationCommand>
{
    public RunCurrencyRevaluationCommandValidator()
    {
        RuleFor(x => x.AccountId).NotEmpty();
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3);
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.GainAccountId).NotEmpty();
        RuleFor(x => x.LossAccountId).NotEmpty();
        RuleFor(x => x)
            .Must(x => x.GainAccountId != x.LossAccountId)
            .WithMessage("The gain and loss accounts must be different.")
            .WithName("LossAccountId");
    }
}
