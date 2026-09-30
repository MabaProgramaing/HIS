using FluentValidation;

namespace GreenLand.Application.Features.Billing.Discounts.Commands.CreateDiscountRuleSet;

public sealed class CreateDiscountRuleSetCommandValidator : AbstractValidator<CreateDiscountRuleSetCommand>
{
    public CreateDiscountRuleSetCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameAr).MaximumLength(200);
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Direction).IsInEnum();
        RuleFor(x => x.Application).IsInEnum();
        RuleFor(x => x.EffectiveTo).GreaterThanOrEqualTo(x => x.EffectiveFrom).When(x => x.EffectiveTo is not null);
        RuleFor(x => x.CustomerId).NotEqual(Guid.Empty).When(x => x.CustomerId is not null);
        RuleFor(x => x.CustomerGroupId).NotEqual(Guid.Empty).When(x => x.CustomerGroupId is not null);
        RuleFor(x => x.SupplierId).NotEqual(Guid.Empty).When(x => x.SupplierId is not null);
        RuleFor(x => x.ContractId).NotEqual(Guid.Empty).When(x => x.ContractId is not null);
    }
}
