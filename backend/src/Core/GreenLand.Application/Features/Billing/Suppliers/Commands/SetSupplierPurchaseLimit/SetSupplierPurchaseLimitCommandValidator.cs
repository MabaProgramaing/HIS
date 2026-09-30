using FluentValidation;

namespace GreenLand.Application.Features.Billing.Suppliers.Commands.SetSupplierPurchaseLimit;

public sealed class SetSupplierPurchaseLimitCommandValidator : AbstractValidator<SetSupplierPurchaseLimitCommand>
{
    public SetSupplierPurchaseLimitCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Limit).GreaterThan(0m).When(x => x.Limit is not null);
    }
}
