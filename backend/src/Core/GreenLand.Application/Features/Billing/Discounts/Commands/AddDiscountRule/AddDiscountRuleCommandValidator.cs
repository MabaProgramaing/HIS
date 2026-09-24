using FluentValidation;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Discounts.Commands.AddDiscountRule;

public sealed class AddDiscountRuleCommandValidator : AbstractValidator<AddDiscountRuleCommand>
{
    public AddDiscountRuleCommandValidator()
    {
        RuleFor(x => x.DiscountRuleSetId).NotEmpty();
        RuleFor(x => x.Stage).IsInEnum();
        RuleFor(x => x.ValueType).IsInEnum();
        RuleFor(x => x.Value).GreaterThan(0m);
        RuleFor(x => x.Value).LessThan(100m).When(x => x.ValueType == InvoiceDiscountType.Percentage);
        RuleFor(x => x.ItemId).NotEqual(Guid.Empty).When(x => x.ItemId is not null);
        RuleFor(x => x.ItemCategoryId).NotEqual(Guid.Empty).When(x => x.ItemCategoryId is not null);
        RuleFor(x => x.MinimumQuantity).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.MinimumAmount).GreaterThanOrEqualTo(0m);
    }
}
