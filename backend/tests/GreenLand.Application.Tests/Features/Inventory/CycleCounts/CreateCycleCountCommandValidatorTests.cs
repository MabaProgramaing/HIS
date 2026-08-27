using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Features.Inventory.CycleCounts.Commands.CreateCycleCount;

namespace GreenLand.Application.Tests.Features.Inventory.CycleCounts;

public class CreateCycleCountCommandValidatorTests
{
    private readonly CreateCycleCountCommandValidator _validator = new();

    [Fact]
    public void CreateCycleCountCommand_RequiresWritePermission()
    {
        var command = new CreateCycleCountCommand(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow), null, null);
        Assert.Equal("inventory:cycle-counts:write", ((IRequirePermission)command).PermissionCode);
    }

    [Fact]
    public void Validate_ValidCommandWithoutItemIds_Passes()
    {
        var command = new CreateCycleCountCommand(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow), "notes", null);

        var result = _validator.Validate(command);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_ValidCommandWithItemIds_Passes()
    {
        var command = new CreateCycleCountCommand(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow), null, [Guid.NewGuid()]);

        var result = _validator.Validate(command);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_EmptyWarehouseId_Fails()
    {
        var command = new CreateCycleCountCommand(Guid.Empty, DateOnly.FromDateTime(DateTime.UtcNow), null, null);

        var result = _validator.Validate(command);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_EmptyItemIdInList_Fails()
    {
        var command = new CreateCycleCountCommand(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow), null, [Guid.Empty]);

        var result = _validator.Validate(command);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_NotesTooLong_Fails()
    {
        var command = new CreateCycleCountCommand(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow), new string('a', 1001), null);

        var result = _validator.Validate(command);

        Assert.False(result.IsValid);
    }
}
