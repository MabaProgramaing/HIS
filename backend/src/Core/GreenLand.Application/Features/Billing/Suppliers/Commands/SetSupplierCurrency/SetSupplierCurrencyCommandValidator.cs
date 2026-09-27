using FluentValidation;

namespace GreenLand.Application.Features.Billing.Suppliers.Commands.SetSupplierCurrency;

public sealed class SetSupplierCurrencyCommandValidator : AbstractValidator<SetSupplierCurrencyCommand>
{
    public SetSupplierCurrencyCommandValidator()
    {
        RuleFor(x => x.SupplierId).NotEmpty();
        RuleFor(x => x.CurrencyCode).Length(3).When(x => x.CurrencyCode is not null);
    }
}
