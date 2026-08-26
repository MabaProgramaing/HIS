using FluentValidation;

namespace GreenLand.Application.Features.Inventory.ItemTags.Commands.UpdateItemTag;

public sealed class UpdateItemTagCommandValidator : AbstractValidator<UpdateItemTagCommand>
{
    public UpdateItemTagCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
    }
}
