using FluentValidation;

namespace GreenLand.Application.Features.Inventory.Suppliers.Commands.CreateSupplier;

public sealed class CreateSupplierCommandValidator : AbstractValidator<CreateSupplierCommand>
{
    public CreateSupplierCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ContactEmail).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.ContactEmail)).MaximumLength(256);
        RuleFor(x => x.ContactPhone).MaximumLength(32);
        RuleFor(x => x.ArabicName).MaximumLength(300);
    }
}
