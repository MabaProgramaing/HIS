using FluentValidation;

namespace GreenLand.Application.Features.Inventory.Items.Commands.UpdateItem;

public sealed class UpdateItemCommandValidator : AbstractValidator<UpdateItemCommand>
{
    public UpdateItemCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(300);
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.BaseUomId).NotEmpty();
        RuleFor(x => x.ArabicName).MaximumLength(300);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.MinQuantity).GreaterThanOrEqualTo(0).When(x => x.MinQuantity.HasValue);
        RuleFor(x => x.Barcode).MaximumLength(64);
        RuleFor(x => x.UnitsPerCarton).GreaterThan(0).When(x => x.UnitsPerCarton.HasValue);
    }
}
