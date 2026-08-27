using FluentValidation;

namespace GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.CreateWarehouseLocation;

public sealed class CreateWarehouseLocationCommandValidator : AbstractValidator<CreateWarehouseLocationCommand>
{
    public CreateWarehouseLocationCommandValidator()
    {
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ArabicName).MaximumLength(300);
        RuleFor(x => x.SecurityClass).MaximumLength(50);
        RuleFor(x => x.Capacity).GreaterThanOrEqualTo(0).When(x => x.Capacity.HasValue);
        RuleFor(x => x)
            .Must(x => !(x.MinTemperatureCelsius.HasValue && x.MaxTemperatureCelsius.HasValue)
                || x.MinTemperatureCelsius <= x.MaxTemperatureCelsius)
            .WithMessage("Minimum temperature cannot exceed the maximum.");
    }
}
