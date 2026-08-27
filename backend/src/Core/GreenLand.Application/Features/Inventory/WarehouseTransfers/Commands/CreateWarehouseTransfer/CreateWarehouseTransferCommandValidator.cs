using FluentValidation;

namespace GreenLand.Application.Features.Inventory.WarehouseTransfers.Commands.CreateWarehouseTransfer;

public sealed class CreateWarehouseTransferCommandValidator : AbstractValidator<CreateWarehouseTransferCommand>
{
    public CreateWarehouseTransferCommandValidator()
    {
        RuleFor(x => x.SourceWarehouseId).NotEmpty();
        RuleFor(x => x.DestinationWarehouseId).NotEmpty();

        RuleFor(x => x.DestinationWarehouseId)
            .NotEqual(x => x.SourceWarehouseId)
            .WithMessage("Source and destination warehouses must be different.");

        RuleFor(x => x.Lines).NotEmpty();

        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.ItemId).NotEmpty();
            line.RuleFor(l => l.Quantity).GreaterThan(0);
        });
    }
}
