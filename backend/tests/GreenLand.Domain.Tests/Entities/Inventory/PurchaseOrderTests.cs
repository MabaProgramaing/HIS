using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

public class PurchaseOrderTests
{
    private static PurchaseOrder CreateDraftWithOneLine(decimal orderedQuantity = 10m)
    {
        var po = PurchaseOrder.Create("PO-1", Guid.NewGuid(), Guid.NewGuid());
        po.AddLine(Guid.NewGuid(), orderedQuantity);
        return po;
    }

    [Fact]
    public void Create_StartsInDraftStatus()
    {
        var po = PurchaseOrder.Create("PO-1", Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal(PurchaseOrderStatus.Draft, po.Status);
        Assert.Empty(po.Lines);
    }

    [Fact]
    public void AddLine_WhileDraft_Succeeds()
    {
        var po = PurchaseOrder.Create("PO-1", Guid.NewGuid(), Guid.NewGuid());

        po.AddLine(Guid.NewGuid(), 5m);

        Assert.Single(po.Lines);
    }

    [Fact]
    public void AddLine_AfterSubmit_Throws()
    {
        var po = CreateDraftWithOneLine();
        po.Submit();

        Assert.Throws<InvalidOperationException>(() => po.AddLine(Guid.NewGuid(), 1m));
    }

    [Fact]
    public void Submit_WithNoLines_Throws()
    {
        var po = PurchaseOrder.Create("PO-1", Guid.NewGuid(), Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => po.Submit());
    }

    [Fact]
    public void Submit_WithLines_MovesToSubmitted()
    {
        var po = CreateDraftWithOneLine();

        po.Submit();

        Assert.Equal(PurchaseOrderStatus.Submitted, po.Status);
    }

    [Fact]
    public void Approve_WhileDraft_Throws()
    {
        var po = CreateDraftWithOneLine();

        Assert.Throws<InvalidOperationException>(() => po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Approve_AfterSubmit_MovesToApprovedAndRecordsWhoApprovedIt()
    {
        var po = CreateDraftWithOneLine();
        po.Submit();
        var approver = Guid.NewGuid();
        var approvedAt = DateTimeOffset.UtcNow;

        po.Approve(approver, approvedAt);

        Assert.Equal(PurchaseOrderStatus.Approved, po.Status);

        // The status was the whole of this test before HIS-180, and approving a purchase order commits money
        // to a supplier -- a status says nothing about who committed it.
        Assert.Equal(approver, po.ApprovedByUserId);
        Assert.Equal(approvedAt, po.ApprovedAt);
    }

    [Fact]
    public void Approve_WithNoApprover_IsAllowedByTheEntity_BecauseTheWorkflowReplayMayHaveNoHumanActor()
    {
        // Deliberate, and the interactive path does NOT rely on it: ApprovePurchaseOrderCommandHandler
        // refuses an unauthenticated caller. An auto-approving workflow definition genuinely has no actor,
        // and a fabricated approver would be worse than an honest null.
        var po = CreateDraftWithOneLine();
        po.Submit();

        po.Approve(approvedByUserId: null, DateTimeOffset.UtcNow);

        Assert.Equal(PurchaseOrderStatus.Approved, po.Status);
        Assert.Null(po.ApprovedByUserId);
        Assert.NotNull(po.ApprovedAt);
    }

    [Fact]
    public void RecordReceipt_BeforeApproval_Throws()
    {
        var po = CreateDraftWithOneLine();
        var lineId = po.Lines.First().Id;

        Assert.Throws<InvalidOperationException>(() => po.RecordReceipt(lineId, 1m));
    }

    [Fact]
    public void RecordReceipt_PartialQuantity_MovesToPartiallyReceived()
    {
        var po = CreateDraftWithOneLine(10m);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        var lineId = po.Lines.First().Id;

        po.RecordReceipt(lineId, 4m);

        Assert.Equal(PurchaseOrderStatus.PartiallyReceived, po.Status);
        Assert.Equal(4m, po.Lines.First().ReceivedQuantity);
        Assert.Equal(6m, po.Lines.First().RemainingQuantity);
    }

    [Fact]
    public void RecordReceipt_FullQuantity_MovesToReceived()
    {
        var po = CreateDraftWithOneLine(10m);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        var lineId = po.Lines.First().Id;

        po.RecordReceipt(lineId, 10m);

        Assert.Equal(PurchaseOrderStatus.Received, po.Status);
        Assert.True(po.Lines.First().IsFullyReceived);
    }

    [Fact]
    public void RecordReceipt_MultipleLines_OnlyFullyReceivedWhenAllLinesComplete()
    {
        var po = PurchaseOrder.Create("PO-1", Guid.NewGuid(), Guid.NewGuid());
        po.AddLine(Guid.NewGuid(), 5m);
        po.AddLine(Guid.NewGuid(), 5m);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);

        var firstLineId = po.Lines.First().Id;
        po.RecordReceipt(firstLineId, 5m);

        Assert.Equal(PurchaseOrderStatus.PartiallyReceived, po.Status);

        var secondLineId = po.Lines.Last().Id;
        po.RecordReceipt(secondLineId, 5m);

        Assert.Equal(PurchaseOrderStatus.Received, po.Status);
    }

    [Fact]
    public void RecordReceipt_ExceedingOrderedQuantity_Throws()
    {
        var po = CreateDraftWithOneLine(10m);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        var lineId = po.Lines.First().Id;

        Assert.Throws<InvalidOperationException>(() => po.RecordReceipt(lineId, 11m));
    }

    [Fact]
    public void RecordReceipt_ForLineNotOnOrder_Throws()
    {
        var po = CreateDraftWithOneLine(10m);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => po.RecordReceipt(Guid.NewGuid(), 1m));
    }

    [Fact]
    public void Cancel_WhileDraft_Succeeds()
    {
        var po = CreateDraftWithOneLine();

        po.Cancel();

        Assert.Equal(PurchaseOrderStatus.Cancelled, po.Status);
    }

    [Fact]
    public void Cancel_AfterFullyReceived_Throws()
    {
        var po = CreateDraftWithOneLine(10m);
        po.Submit();
        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);
        po.RecordReceipt(po.Lines.First().Id, 10m);

        Assert.Throws<InvalidOperationException>(() => po.Cancel());
    }

    [Fact]
    public void Cancel_AlreadyCancelled_Throws()
    {
        var po = CreateDraftWithOneLine();
        po.Cancel();

        Assert.Throws<InvalidOperationException>(() => po.Cancel());
    }

    [Fact]
    public void UpdateHeader_WhileDraft_Succeeds()
    {
        var po = CreateDraftWithOneLine();
        var newSupplierId = Guid.NewGuid();
        var newWarehouseId = Guid.NewGuid();

        po.UpdateHeader(newSupplierId, newWarehouseId);

        Assert.Equal(newSupplierId, po.SupplierId);
        Assert.Equal(newWarehouseId, po.WarehouseId);
    }

    [Fact]
    public void UpdateHeader_AfterSubmit_Throws()
    {
        var po = CreateDraftWithOneLine();
        po.Submit();

        Assert.Throws<InvalidOperationException>(() => po.UpdateHeader(Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public void UpdateHeader_AfterCancel_Throws()
    {
        var po = CreateDraftWithOneLine();
        po.Cancel();

        Assert.Throws<InvalidOperationException>(() => po.UpdateHeader(Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public void UpdateLine_WhileDraft_Succeeds()
    {
        var po = CreateDraftWithOneLine();
        var lineId = po.Lines.First().Id;

        po.UpdateLine(lineId, 20m, 2m, 5m);

        var line = po.Lines.First();
        Assert.Equal(20m, line.OrderedQuantity);
        Assert.Equal(2m, line.BonusQuantity);
        Assert.Equal(5m, line.UnitCost);
    }

    [Fact]
    public void UpdateLine_AfterSubmit_Throws()
    {
        var po = CreateDraftWithOneLine();
        var lineId = po.Lines.First().Id;
        po.Submit();

        Assert.Throws<InvalidOperationException>(() => po.UpdateLine(lineId, 20m));
    }

    [Fact]
    public void UpdateLine_AfterCancel_Throws()
    {
        var po = CreateDraftWithOneLine();
        var lineId = po.Lines.First().Id;
        po.Cancel();

        Assert.Throws<InvalidOperationException>(() => po.UpdateLine(lineId, 20m));
    }

    [Fact]
    public void UpdateLine_NonExistentLine_Throws()
    {
        var po = CreateDraftWithOneLine();

        Assert.Throws<InvalidOperationException>(() => po.UpdateLine(Guid.NewGuid(), 20m));
    }

    [Fact]
    public void RemoveLine_WhileDraft_Succeeds()
    {
        var po = CreateDraftWithOneLine();
        var lineId = po.Lines.First().Id;

        po.RemoveLine(lineId);

        Assert.Empty(po.Lines);
    }

    [Fact]
    public void RemoveLine_AfterSubmit_Throws()
    {
        var po = CreateDraftWithOneLine();
        var lineId = po.Lines.First().Id;
        po.Submit();

        Assert.Throws<InvalidOperationException>(() => po.RemoveLine(lineId));
    }

    [Fact]
    public void RemoveLine_AfterCancel_Throws()
    {
        var po = CreateDraftWithOneLine();
        var lineId = po.Lines.First().Id;
        po.Cancel();

        Assert.Throws<InvalidOperationException>(() => po.RemoveLine(lineId));
    }

    [Fact]
    public void RemoveLine_NonExistentLine_Throws()
    {
        var po = CreateDraftWithOneLine();

        Assert.Throws<InvalidOperationException>(() => po.RemoveLine(Guid.NewGuid()));
    }

    [Fact]
    public void Submit_RaisesPurchaseOrderSubmittedDomainEvent()
    {
        var po = CreateDraftWithOneLine();

        po.Submit();

        Assert.Contains(po.DomainEvents, e => e is PurchaseOrderSubmittedDomainEvent);
    }

    [Fact]
    public void Approve_RaisesPurchaseOrderApprovedDomainEvent()
    {
        var po = CreateDraftWithOneLine();
        po.Submit();

        po.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Contains(po.DomainEvents, e => e is PurchaseOrderApprovedDomainEvent);
    }
}
