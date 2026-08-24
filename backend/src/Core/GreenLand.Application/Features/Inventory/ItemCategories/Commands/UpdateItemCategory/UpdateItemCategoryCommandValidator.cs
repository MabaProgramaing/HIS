using FluentValidation;

namespace GreenLand.Application.Features.Inventory.ItemCategories.Commands.UpdateItemCategory;

public sealed class UpdateItemCategoryCommandValidator : AbstractValidator<UpdateItemCategoryCommand>
{
    public UpdateItemCategoryCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ArabicName).MaximumLength(200);
    }
}
