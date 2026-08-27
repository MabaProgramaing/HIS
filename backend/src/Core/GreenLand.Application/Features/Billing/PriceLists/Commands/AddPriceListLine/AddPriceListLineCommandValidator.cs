using FluentValidation;

namespace GreenLand.Application.Features.Billing.PriceLists.Commands.AddPriceListLine;

public sealed class AddPriceListLineCommandValidator : AbstractValidator<AddPriceListLineCommand>
{
    public AddPriceListLineCommandValidator()
    {
        RuleFor(x => x.PriceListId).NotEmpty();
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Price).GreaterThan(0m);
        RuleFor(x => x.MinimumQuantity).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.EffectiveTo).GreaterThanOrEqualTo(x => x.EffectiveFrom).When(x => x.EffectiveTo is not null);
    }
}
