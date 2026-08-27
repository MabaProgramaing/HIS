using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Features.Inventory.WarehouseTransfers.Commands.CreateWarehouseTransfer;

namespace GreenLand.Application.Tests.Features.Inventory.WarehouseTransfers;

public class CreateWarehouseTransferCommandValidatorTests
{
    private readonly CreateWarehouseTransferCommandValidator _validator = new();

    [Fact]
    public void CreateWarehouseTransferCommand_RequiresWritePermission()
    {
        var command = new CreateWarehouseTransferCommand(Guid.NewGuid(), Guid.NewGuid(), null, []);
        Assert.Equal("inventory:transfers:write", ((IRequirePermission)command).PermissionCode);
    }

    [Fact]
    public void Validate_ValidCommand_Passes()
    {
        var command = new CreateWarehouseTransferCommand(
            Guid.NewGuid(), Guid.NewGuid(), "REF-1", [new CreateWarehouseTransferLineInput(Guid.NewGuid(), 5m)]);

        var result = _validator.Validate(command);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_SourceEqualsDestination_Fails()
    {
        var warehouseId = Guid.NewGuid();
        var command = new CreateWarehouseTransferCommand(
            warehouseId, warehouseId, null, [new CreateWarehouseTransferLineInput(Guid.NewGuid(), 5m)]);

        var result = _validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateWarehouseTransferCommand.DestinationWarehouseId));
    }

    [Fact]
    public void Validate_NoLines_Fails()
    {
        var command = new CreateWarehouseTransferCommand(Guid.NewGuid(), Guid.NewGuid(), null, []);

        var result = _validator.Validate(command);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_ZeroQuantityLine_Fails()
    {
        var command = new CreateWarehouseTransferCommand(
            Guid.NewGuid(), Guid.NewGuid(), null, [new CreateWarehouseTransferLineInput(Guid.NewGuid(), 0m)]);

        var result = _validator.Validate(command);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_EmptySourceWarehouseId_Fails()
    {
        var command = new CreateWarehouseTransferCommand(
            Guid.Empty, Guid.NewGuid(), null, [new CreateWarehouseTransferLineInput(Guid.NewGuid(), 5m)]);

        var result = _validator.Validate(command);

        Assert.False(result.IsValid);
    }
}
