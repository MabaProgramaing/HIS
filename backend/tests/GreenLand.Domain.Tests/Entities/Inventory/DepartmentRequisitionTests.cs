using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

public class DepartmentRequisitionTests
{
    private static readonly Guid RequestingWarehouseId = Guid.NewGuid();
    private static readonly Guid SupplyingWarehouseId = Guid.NewGuid();
    private static readonly Guid IssuerId = Guid.NewGuid();
    private static readonly Guid ReceiverId = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 8, 28, 12, 0, 0, TimeSpan.Zero);

    private static DepartmentRequisition CreateRequisition() =>
        DepartmentRequisition.Create(id => $"DRQ-{id}", RequestingWarehouseId, SupplyingWarehouseId);

    /// <summary>Walks a requisition to the point where stock can be issued against it.</summary>
    private static (DepartmentRequisition Requisition, Guid LineId) Approved(decimal requestedQuantity = 10m)
    {
        var requisition = CreateRequisition();
        var line = requisition.AddLine(Guid.NewGuid(), requestedQuantity);
        requisition.Submit();
        requisition.RecordApprovalOutcome(approved: true);

        return (requisition, line.Id);
    }

    [Fact]
    public void Create_StartsAsADraft()
    {
        var requisition = CreateRequisition();

        Assert.Equal(DepartmentRequisitionStatus.Draft, requisition.Status);
        Assert.Empty(requisition.Lines);
    }

    [Fact]
    public void Create_FromAndToTheSameStore_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            DepartmentRequisition.Create(id => $"DRQ-{id}", RequestingWarehouseId, RequestingWarehouseId));
    }

    [Fact]
    public void AddLine_SameItemTwice_Throws()
    {
        var requisition = CreateRequisition();
        var itemId = Guid.NewGuid();
        requisition.AddLine(itemId, 5m);

        Assert.Throws<InvalidOperationException>(() => requisition.AddLine(itemId, 3m));
    }

    [Fact]
    public void Submit_WithNoLines_Throws()
    {
        var requisition = CreateRequisition();

        Assert.Throws<InvalidOperationException>(() => requisition.Submit());
    }

    [Fact]
    public void RecordApprovalOutcome_IsIdempotent()
    {
        var (requisition, _) = Approved();

        // A redelivered workflow outcome must not throw.
        requisition.RecordApprovalOutcome(approved: true);

        Assert.Equal(DepartmentRequisitionStatus.Approved, requisition.Status);
    }

    [Fact]
    public void PartialIssue_LeavesAnExplicitBackorder()
    {
        var (requisition, lineId) = Approved(requestedQuantity: 10m);

        requisition.RecordIssue(lineId, 6m);
        requisition.MarkIssued(IssuerId, Now);

        Assert.Equal(6m, requisition.TotalIssuedQuantity);
        Assert.Equal(4m, requisition.TotalOutstandingQuantity);
        Assert.True(requisition.HasBackorder);
    }

    [Fact]
    public void RecordIssue_MoreThanOutstanding_Throws()
    {
        var (requisition, lineId) = Approved(requestedQuantity: 10m);
        requisition.RecordIssue(lineId, 6m);

        Assert.Throws<InvalidOperationException>(() => requisition.RecordIssue(lineId, 6m));
    }

    [Fact]
    public void RecordUnfulfilled_ClosesTheGapExplicitly()
    {
        var (requisition, lineId) = Approved(requestedQuantity: 10m);
        requisition.RecordIssue(lineId, 6m);
        requisition.MarkIssued(IssuerId, Now);

        requisition.RecordUnfulfilled(lineId, 4m, "Out of stock at the main store.");

        Assert.Equal(0m, requisition.TotalOutstandingQuantity);
        Assert.False(requisition.HasBackorder);
        Assert.Equal("Out of stock at the main store.", requisition.Lines.First().UnfulfilledReason);
    }

    [Fact]
    public void RecordUnfulfilled_WithoutAReason_Throws()
    {
        var (requisition, lineId) = Approved();

        Assert.Throws<ArgumentException>(() => requisition.RecordUnfulfilled(lineId, 4m, "   "));
    }

    [Fact]
    public void RecordUnfulfilled_MoreThanOutstanding_Throws()
    {
        var (requisition, lineId) = Approved(requestedQuantity: 10m);

        Assert.Throws<InvalidOperationException>(() => requisition.RecordUnfulfilled(lineId, 12m, "Gone."));
    }

    [Fact]
    public void MarkIssued_WithNothingIssued_Throws()
    {
        var (requisition, _) = Approved();

        Assert.Throws<InvalidOperationException>(() => requisition.MarkIssued(IssuerId, Now));
    }

    [Fact]
    public void ConfirmReceipt_MovesToReceived()
    {
        var (requisition, lineId) = Approved();
        requisition.RecordIssue(lineId, 10m);
        requisition.MarkIssued(IssuerId, Now);

        requisition.ConfirmReceipt(ReceiverId, Now.AddHours(1));

        Assert.Equal(DepartmentRequisitionStatus.Received, requisition.Status);
        Assert.Equal(ReceiverId, requisition.ReceivedByUserId);
    }

    [Fact]
    public void ConfirmReceipt_BeforeIssue_Throws()
    {
        var (requisition, _) = Approved();

        Assert.Throws<InvalidOperationException>(() => requisition.ConfirmReceipt(ReceiverId, Now));
    }

    [Fact]
    public void Close_WithOutstandingQuantityAndNoExplanation_Throws()
    {
        var (requisition, lineId) = Approved(requestedQuantity: 10m);
        requisition.RecordIssue(lineId, 6m);
        requisition.MarkIssued(IssuerId, Now);
        requisition.ConfirmReceipt(ReceiverId, Now.AddHours(1));

        // Closing on a shortfall without saying why would lose the fact the ward never got it.
        Assert.Throws<InvalidOperationException>(() => requisition.Close(null));
    }

    [Fact]
    public void Close_WithOutstandingQuantityAndAnExplanation_Succeeds()
    {
        var (requisition, lineId) = Approved(requestedQuantity: 10m);
        requisition.RecordIssue(lineId, 6m);
        requisition.MarkIssued(IssuerId, Now);
        requisition.ConfirmReceipt(ReceiverId, Now.AddHours(1));

        requisition.Close("Ward sourced the balance elsewhere.");

        Assert.Equal(DepartmentRequisitionStatus.Closed, requisition.Status);
        Assert.Equal("Ward sourced the balance elsewhere.", requisition.ClosureExplanation);
    }

    [Fact]
    public void Close_FullyFulfilled_NeedsNoExplanation()
    {
        var (requisition, lineId) = Approved(requestedQuantity: 10m);
        requisition.RecordIssue(lineId, 10m);
        requisition.MarkIssued(IssuerId, Now);
        requisition.ConfirmReceipt(ReceiverId, Now.AddHours(1));

        requisition.Close(null);

        Assert.Equal(DepartmentRequisitionStatus.Closed, requisition.Status);
    }

    [Fact]
    public void Cancel_AfterIssue_Throws()
    {
        var (requisition, lineId) = Approved();
        requisition.RecordIssue(lineId, 10m);
        requisition.MarkIssued(IssuerId, Now);

        Assert.Throws<InvalidOperationException>(() => requisition.Cancel());
    }
}
