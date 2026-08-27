using FluentValidation;

namespace GreenLand.Application.Features.Inventory.ItemTags.Commands.CreateItemTag;

public sealed class CreateItemTagCommandValidator : AbstractValidator<CreateItemTagCommand>
{
    public CreateItemTagCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ArabicName).MaximumLength(200).When(x => x.ArabicName is not null);
    }
}
