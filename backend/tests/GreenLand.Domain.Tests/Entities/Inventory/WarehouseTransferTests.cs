using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

public class WarehouseTransferTests
{
    private static readonly Guid SourceWarehouseId = Guid.NewGuid();
    private static readonly Guid DestinationWarehouseId = Guid.NewGuid();

    private static WarehouseTransfer CreateTransfer(string? referenceNumber = null) =>
        WarehouseTransfer.Create(id => $"XFR-{id}", SourceWarehouseId, DestinationWarehouseId, referenceNumber);

    [Fact]
    public void Create_ValidInput_StartsCompletedWithNoLines()
    {
        var transfer = CreateTransfer();

        Assert.Equal(WarehouseTransferStatus.Completed, transfer.Status);
        Assert.Empty(transfer.Lines);
        Assert.Equal(SourceWarehouseId, transfer.SourceWarehouseId);
        Assert.Equal(DestinationWarehouseId, transfer.DestinationWarehouseId);
        Assert.False(string.IsNullOrWhiteSpace(transfer.Number));
    }

    [Fact]
    public void Create_SameSourceAndDestination_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            WarehouseTransfer.Create(id => $"XFR-{id}", SourceWarehouseId, SourceWarehouseId));
    }

    [Fact]
    public void Create_EmptySourceWarehouse_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            WarehouseTransfer.Create(id => $"XFR-{id}", Guid.Empty, DestinationWarehouseId));
    }

    [Fact]
    public void Create_EmptyDestinationWarehouse_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            WarehouseTransfer.Create(id => $"XFR-{id}", SourceWarehouseId, Guid.Empty));
    }

    [Fact]
    public void Create_BlankNumberFromFactory_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            WarehouseTransfer.Create(_ => "  ", SourceWarehouseId, DestinationWarehouseId));
    }

    [Fact]
    public void Create_TrimsReferenceNumber()
    {
        var transfer = CreateTransfer("  REF-1  ");

        Assert.Equal("REF-1", transfer.ReferenceNumber);
    }

    [Fact]
    public void Create_BlankReferenceNumber_BecomesNull()
    {
        var transfer = CreateTransfer("   ");

        Assert.Null(transfer.ReferenceNumber);
    }

    [Fact]
    public void AddLine_ValidInput_AddsLine()
    {
        var transfer = CreateTransfer();
        var itemId = Guid.NewGuid();

        transfer.AddLine(itemId, 5m);

        Assert.Single(transfer.Lines);
        Assert.Equal(itemId, transfer.Lines.First().ItemId);
        Assert.Equal(5m, transfer.Lines.First().Quantity);
    }

    [Fact]
    public void AddLine_MultipleLines_AllRetained()
    {
        var transfer = CreateTransfer();

        transfer.AddLine(Guid.NewGuid(), 5m);
        transfer.AddLine(Guid.NewGuid(), 10m);

        Assert.Equal(2, transfer.Lines.Count);
    }

    [Fact]
    public void AddLine_ZeroQuantity_Throws()
    {
        var transfer = CreateTransfer();

        Assert.Throws<ArgumentOutOfRangeException>(() => transfer.AddLine(Guid.NewGuid(), 0m));
    }

    [Fact]
    public void AddLine_NegativeQuantity_Throws()
    {
        var transfer = CreateTransfer();

        Assert.Throws<ArgumentOutOfRangeException>(() => transfer.AddLine(Guid.NewGuid(), -1m));
    }

    [Fact]
    public void AddLine_EmptyItemId_Throws()
    {
        var transfer = CreateTransfer();

        Assert.Throws<ArgumentException>(() => transfer.AddLine(Guid.Empty, 5m));
    }

    [Fact]
    public void Void_WhenCompleted_TransitionsToVoided()
    {
        var transfer = CreateTransfer();

        transfer.Void();

        Assert.Equal(WarehouseTransferStatus.Voided, transfer.Status);
    }

    [Fact]
    public void Void_WhenAlreadyVoided_Throws()
    {
        var transfer = CreateTransfer();
        transfer.Void();

        Assert.Throws<InvalidOperationException>(() => transfer.Void());
    }
}
