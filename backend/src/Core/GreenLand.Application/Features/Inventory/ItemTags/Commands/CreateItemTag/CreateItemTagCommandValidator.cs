using FluentValidation;

namespace GreenLand.Application.Features.Inventory.ItemTags.Commands.CreateItemTag;

public sealed class CreateItemTagCommandValidator : AbstractValidator<CreateItemTagCommand>
{
    public CreateItemTagCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
    }
}
