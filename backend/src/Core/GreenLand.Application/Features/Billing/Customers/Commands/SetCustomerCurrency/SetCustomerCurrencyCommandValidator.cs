using FluentValidation;

namespace GreenLand.Application.Features.Billing.Customers.Commands.SetCustomerCurrency;

public sealed class SetCustomerCurrencyCommandValidator : AbstractValidator<SetCustomerCurrencyCommand>
{
    public SetCustomerCurrencyCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.CurrencyCode).Length(3).When(x => x.CurrencyCode is not null);
    }
}
