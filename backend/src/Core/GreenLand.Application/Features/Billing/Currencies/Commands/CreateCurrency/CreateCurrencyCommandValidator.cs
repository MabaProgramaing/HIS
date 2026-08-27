using FluentValidation;

namespace GreenLand.Application.Features.Billing.Currencies.Commands.CreateCurrency;

public sealed class CreateCurrencyCommandValidator : AbstractValidator<CreateCurrencyCommand>
{
    public CreateCurrencyCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().Length(3);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Symbol).NotEmpty().MaximumLength(8);
        RuleFor(x => x.DecimalPlaces).InclusiveBetween(0, 6);
    }
}
