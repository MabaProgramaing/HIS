using FluentValidation;

namespace GreenLand.Application.Features.Inventory.Warehouses.Commands.UpdateWarehouseManager;

public sealed class UpdateWarehouseManagerCommandValidator : AbstractValidator<UpdateWarehouseManagerCommand>
{
    public UpdateWarehouseManagerCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ManagerName).MaximumLength(150);
        RuleFor(x => x.ManagerContact).MaximumLength(150);
    }
}
