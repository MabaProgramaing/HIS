using FluentValidation;

namespace GreenLand.Application.Features.Inventory.Items.Commands.CreateItem;

public sealed class CreateItemCommandValidator : AbstractValidator<CreateItemCommand>
{
    public CreateItemCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(300);
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.BaseUomId).NotEmpty();
        RuleFor(x => x.ArabicName).MaximumLength(300);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.MinQuantity).GreaterThanOrEqualTo(0).When(x => x.MinQuantity.HasValue);
        RuleFor(x => x.Barcode).MaximumLength(64);
        RuleFor(x => x.UnitsPerCarton).GreaterThan(0).When(x => x.UnitsPerCarton.HasValue);

        // The check digit is the whole value of a GTIN over a free-text code: catching a transposed
        // pair here is cheaper than discovering it when the product will not scan at the bedside.
        RuleFor(x => x.Gtin)
            .Must(g => GreenLand.Domain.Entities.Inventory.Gs1CheckDigit.NormaliseGtin(g) != null)
            .WithMessage("A GTIN must be 8, 12, 13 or 14 digits ending in a valid GS1 check digit.")
            .When(x => !string.IsNullOrWhiteSpace(x.Gtin));
        RuleFor(x => x.UdiDeviceIdentifier).MaximumLength(64);
    }
}
