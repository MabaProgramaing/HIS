using FluentValidation;

namespace GreenLand.Application.Features.Billing.ExchangeRates.Commands.CreateExchangeRate;

public sealed class CreateExchangeRateCommandValidator : AbstractValidator<CreateExchangeRateCommand>
{
    public CreateExchangeRateCommandValidator()
    {
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3);
        RuleFor(x => x.Rate).GreaterThan(0m);
    }
}
