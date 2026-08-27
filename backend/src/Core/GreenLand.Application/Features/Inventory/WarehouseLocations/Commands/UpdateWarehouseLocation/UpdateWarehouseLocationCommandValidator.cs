using FluentValidation;

namespace GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.UpdateWarehouseLocation;

public sealed class UpdateWarehouseLocationCommandValidator : AbstractValidator<UpdateWarehouseLocationCommand>
{
    public UpdateWarehouseLocationCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ArabicName).MaximumLength(300);
    }
}
