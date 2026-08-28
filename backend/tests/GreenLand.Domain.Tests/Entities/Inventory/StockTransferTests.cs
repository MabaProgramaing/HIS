using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

public class StockTransferTests
{
    private static readonly Guid SourceWarehouseId = Guid.NewGuid();
    private static readonly Guid DestinationWarehouseId = Guid.NewGuid();
    private static readonly Guid DispatcherId = Guid.NewGuid();
    private static readonly Guid ReceiverId = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 8, 28, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Walks a transfer to the point where stock can be dispatched.</summary>
    private static (StockTransfer Transfer, Guid LineId) Approved(decimal quantity = 10m)
    {
        var transfer = StockTransfer.Create(id => $"STR-{id}", SourceWarehouseId, DestinationWarehouseId);
        var line = transfer.AddLine(Guid.NewGuid(), quantity);
        transfer.Submit();
        transfer.RecordApprovalOutcome(approved: true);

        return (transfer, line.Id);
    }

    [Fact]
    public void Create_StartsAsADraft()
    {
        var (transfer, _) = (StockTransfer.Create(id => $"STR-{id}", SourceWarehouseId, DestinationWarehouseId), Guid.Empty);

        Assert.Equal(StockTransferStatus.Draft, transfer.Status);
    }

    [Fact]
    public void Create_BetweenTheSameWarehouse_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            StockTransfer.Create(id => $"STR-{id}", SourceWarehouseId, SourceWarehouseId));
    }

    [Fact]
    public void Dispatch_MovesToInTransit()
    {
        var (transfer, lineId) = Approved();

        transfer.RecordDispatch(lineId, 10m);
        transfer.MarkDispatched(DispatcherId, Now);

        Assert.Equal(StockTransferStatus.InTransit, transfer.Status);
        Assert.Equal(10m, transfer.TotalDispatchedQuantity);
    }

    [Fact]
    public void Dispatch_SupportsSplitShipments()
    {
        var (transfer, lineId) = Approved(quantity: 10m);

        transfer.RecordDispatch(lineId, 6m);

        // The rest can still go on a later run.
        Assert.Equal(6m, transfer.TotalDispatchedQuantity);
        Assert.Equal(4m, transfer.Lines.First().Quantity - transfer.Lines.First().DispatchedQuantity);
    }

    [Fact]
    public void Dispatch_MoreThanTheLineQuantity_Throws()
    {
        var (transfer, lineId) = Approved(quantity: 10m);

        Assert.Throws<InvalidOperationException>(() => transfer.RecordDispatch(lineId, 12m));
    }

    [Fact]
    public void ReceiveEverythingDispatched_LeavesNoDiscrepancy()
    {
        var (transfer, lineId) = Approved();
        transfer.RecordDispatch(lineId, 10m);
        transfer.MarkDispatched(DispatcherId, Now);

        transfer.RecordReceipt(lineId, 10m);
        transfer.ConfirmReceipt(ReceiverId, Now.AddHours(2));

        Assert.Equal(StockTransferStatus.Received, transfer.Status);
        Assert.False(transfer.HasDiscrepancy);
    }

    [Fact]
    public void DispatchTenReceiveNine_RecordsADiscrepancy()
    {
        var (transfer, lineId) = Approved();
        transfer.RecordDispatch(lineId, 10m);
        transfer.MarkDispatched(DispatcherId, Now);

        transfer.RecordReceipt(lineId, 9m);
        transfer.ConfirmReceipt(ReceiverId, Now.AddHours(2));

        // The spec's "Transfer Discrepancy" case: one unit left and never arrived.
        Assert.True(transfer.HasDiscrepancy);
        Assert.Equal(1m, transfer.TotalVarianceQuantity);
    }

    [Fact]
    public void ConfirmReceipt_ByTheDispatcher_Throws()
    {
        var (transfer, lineId) = Approved();
        transfer.RecordDispatch(lineId, 10m);
        transfer.MarkDispatched(DispatcherId, Now);
        transfer.RecordReceipt(lineId, 10m);

        // A transfer confirmed by the same hands that sent it proves nothing about arrival.
        Assert.Throws<InvalidOperationException>(() => transfer.ConfirmReceipt(DispatcherId, Now.AddHours(2)));
    }

    [Fact]
    public void Receive_MoreThanWasDispatched_Throws()
    {
        var (transfer, lineId) = Approved();
        transfer.RecordDispatch(lineId, 8m);
        transfer.MarkDispatched(DispatcherId, Now);

        Assert.Throws<InvalidOperationException>(() => transfer.RecordReceipt(lineId, 9m));
    }

    [Fact]
    public void Close_WithAnUnresolvedDiscrepancy_Throws()
    {
        var (transfer, lineId) = Approved();
        transfer.RecordDispatch(lineId, 10m);
        transfer.MarkDispatched(DispatcherId, Now);
        transfer.RecordReceipt(lineId, 9m);
        transfer.ConfirmReceipt(ReceiverId, Now.AddHours(2));

        Assert.Throws<InvalidOperationException>(() => transfer.Close());
    }

    [Fact]
    public void Close_AfterResolvingTheDiscrepancy_Succeeds()
    {
        var (transfer, lineId) = Approved();
        transfer.RecordDispatch(lineId, 10m);
        transfer.MarkDispatched(DispatcherId, Now);
        transfer.RecordReceipt(lineId, 9m);
        transfer.ConfirmReceipt(ReceiverId, Now.AddHours(2));

        transfer.ResolveDiscrepancy(lineId, TransferDiscrepancyResolution.WrittenOff, "Lost in transit.");
        transfer.Close();

        Assert.Equal(StockTransferStatus.Closed, transfer.Status);
    }

    [Fact]
    public void ResolveDiscrepancy_ToPending_Throws()
    {
        var (transfer, lineId) = Approved();
        transfer.RecordDispatch(lineId, 10m);
        transfer.MarkDispatched(DispatcherId, Now);
        transfer.RecordReceipt(lineId, 9m);
        transfer.ConfirmReceipt(ReceiverId, Now.AddHours(2));

        Assert.Throws<ArgumentException>(() =>
            transfer.ResolveDiscrepancy(lineId, TransferDiscrepancyResolution.Pending, null));
    }

    [Fact]
    public void ResolveDiscrepancy_OnALineWithoutOne_Throws()
    {
        var (transfer, lineId) = Approved();
        transfer.RecordDispatch(lineId, 10m);
        transfer.MarkDispatched(DispatcherId, Now);
        transfer.RecordReceipt(lineId, 10m);
        transfer.ConfirmReceipt(ReceiverId, Now.AddHours(2));

        Assert.Throws<InvalidOperationException>(() =>
            transfer.ResolveDiscrepancy(lineId, TransferDiscrepancyResolution.WrittenOff, null));
    }

    [Fact]
    public void RecordApprovalOutcome_IsIdempotent()
    {
        var (transfer, _) = Approved();

        transfer.RecordApprovalOutcome(approved: true);

        Assert.Equal(StockTransferStatus.Approved, transfer.Status);
    }

    [Fact]
    public void Cancel_AfterDispatch_Throws()
    {
        var (transfer, lineId) = Approved();
        transfer.RecordDispatch(lineId, 10m);
        transfer.MarkDispatched(DispatcherId, Now);

        Assert.Throws<InvalidOperationException>(() => transfer.Cancel());
    }
}
