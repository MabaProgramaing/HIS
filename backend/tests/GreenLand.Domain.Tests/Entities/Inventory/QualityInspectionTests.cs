using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

public class QualityInspectionTests
{
    private static readonly Guid GoodsReceiptId = Guid.NewGuid();
    private static readonly Guid InspectorUserId = Guid.NewGuid();
    private static readonly Guid PurchaseOrderId = Guid.NewGuid();

    private static QualityInspection CreateInspection() =>
        QualityInspection.Create(id => $"QI-{id}", GoodsReceiptId, InspectorUserId, DateTimeOffset.UtcNow);

    [Fact]
    public void Create_ValidInput_StartsDraftWithNoLines()
    {
        var inspection = CreateInspection();

        Assert.Equal(QualityInspectionStatus.Draft, inspection.Status);
        Assert.Empty(inspection.Lines);
    }

    [Fact]
    public void AddLine_FullyAccepted_IsAcceptedAndReleasesEverything()
    {
        var inspection = CreateInspection();

        var line = inspection.AddLine(Guid.NewGuid(), Guid.NewGuid(), receivedQuantity: 10m, acceptedQuantity: 10m, rejectedQuantity: 0m);

        Assert.Equal(QualityInspectionLineOutcome.Accepted, line.Outcome);
        Assert.Equal(10m, inspection.TotalAcceptedQuantity);
        Assert.Equal(0m, inspection.TotalRejectedQuantity);
    }

    [Fact]
    public void AddLine_RejectedWithoutDisposition_IsQuarantined()
    {
        var inspection = CreateInspection();

        var line = inspection.AddLine(Guid.NewGuid(), Guid.NewGuid(), 10m, acceptedQuantity: 6m, rejectedQuantity: 4m);

        // Undecided rejected material is held, not written off — it may yet come back.
        Assert.Equal(QualityInspectionLineOutcome.Quarantined, line.Outcome);
        Assert.Equal(StockStatus.Quarantine, line.RejectedIntoStatus);
    }

    [Fact]
    public void AddLine_RejectedWithDispositionAndSomeAccepted_IsPartiallyAccepted()
    {
        var inspection = CreateInspection();

        var line = inspection.AddLine(
            Guid.NewGuid(), Guid.NewGuid(), 10m, acceptedQuantity: 6m, rejectedQuantity: 4m,
            disposition: RejectedMaterialDisposition.SupplierReturn);

        Assert.Equal(QualityInspectionLineOutcome.PartiallyAccepted, line.Outcome);
        Assert.Equal(StockStatus.Rejected, line.RejectedIntoStatus);
    }

    [Fact]
    public void AddLine_AllRejectedWithDisposition_IsRejected()
    {
        var inspection = CreateInspection();

        var line = inspection.AddLine(
            Guid.NewGuid(), Guid.NewGuid(), 10m, acceptedQuantity: 0m, rejectedQuantity: 10m,
            disposition: RejectedMaterialDisposition.Disposal);

        Assert.Equal(QualityInspectionLineOutcome.Rejected, line.Outcome);
    }

    [Fact]
    public void AddLine_ReworkDisposition_StaysQuarantined()
    {
        var inspection = CreateInspection();

        var line = inspection.AddLine(
            Guid.NewGuid(), Guid.NewGuid(), 10m, acceptedQuantity: 0m, rejectedQuantity: 10m,
            disposition: RejectedMaterialDisposition.ReworkAndReinspect);

        // Material going back for rework has not left the building; it is still held.
        Assert.Equal(QualityInspectionLineOutcome.Quarantined, line.Outcome);
    }

    [Fact]
    public void AddLine_QuantitiesThatDoNotAddUp_Throws()
    {
        var inspection = CreateInspection();

        Assert.Throws<ArgumentException>(() =>
            inspection.AddLine(Guid.NewGuid(), Guid.NewGuid(), 10m, acceptedQuantity: 6m, rejectedQuantity: 2m));
    }

    [Fact]
    public void AddLine_MissingQuantityCompletesTheSplit()
    {
        var inspection = CreateInspection();

        var line = inspection.AddLine(
            Guid.NewGuid(), Guid.NewGuid(), 10m, acceptedQuantity: 6m, rejectedQuantity: 2m, missingQuantity: 2m);

        Assert.Equal(2m, line.MissingQuantity);
    }

    [Fact]
    public void AddLine_DamagedExceedingRejected_Throws()
    {
        var inspection = CreateInspection();

        Assert.Throws<ArgumentException>(() => inspection.AddLine(
            Guid.NewGuid(), Guid.NewGuid(), 10m, acceptedQuantity: 8m, rejectedQuantity: 2m, damagedQuantity: 5m));
    }

    [Fact]
    public void AddLine_DispositionWithNothingRejected_Throws()
    {
        var inspection = CreateInspection();

        Assert.Throws<ArgumentException>(() => inspection.AddLine(
            Guid.NewGuid(), Guid.NewGuid(), 10m, acceptedQuantity: 10m, rejectedQuantity: 0m,
            disposition: RejectedMaterialDisposition.Disposal));
    }

    [Fact]
    public void AddLine_SameReceiptLineTwice_Throws()
    {
        var inspection = CreateInspection();
        var receiptLineId = Guid.NewGuid();
        inspection.AddLine(receiptLineId, Guid.NewGuid(), 10m, 10m, 0m);

        Assert.Throws<InvalidOperationException>(() =>
            inspection.AddLine(receiptLineId, Guid.NewGuid(), 10m, 10m, 0m));
    }

    [Fact]
    public void Complete_WithNoLines_Throws()
    {
        var inspection = CreateInspection();

        Assert.Throws<InvalidOperationException>(() => inspection.Complete(allReceiptLinesInspected: true, PurchaseOrderId));
    }

    [Fact]
    public void Complete_Twice_Throws()
    {
        var inspection = CreateInspection();
        inspection.AddLine(Guid.NewGuid(), Guid.NewGuid(), 10m, 10m, 0m);
        inspection.Complete(allReceiptLinesInspected: true, PurchaseOrderId);

        Assert.Throws<InvalidOperationException>(() => inspection.Complete(allReceiptLinesInspected: true, PurchaseOrderId));
    }

    [Fact]
    public void AddLine_AfterCompletion_Throws()
    {
        var inspection = CreateInspection();
        inspection.AddLine(Guid.NewGuid(), Guid.NewGuid(), 10m, 10m, 0m);
        inspection.Complete(allReceiptLinesInspected: false, PurchaseOrderId);

        Assert.Throws<InvalidOperationException>(() => inspection.AddLine(Guid.NewGuid(), Guid.NewGuid(), 5m, 5m, 0m));
    }

    [Fact]
    public void SetDisposition_OnRejectedLine_Updates()
    {
        var inspection = CreateInspection();
        var line = inspection.AddLine(Guid.NewGuid(), Guid.NewGuid(), 10m, 6m, 4m);

        line.SetDisposition(RejectedMaterialDisposition.SupplierReturn);

        Assert.Equal(RejectedMaterialDisposition.SupplierReturn, line.Disposition);
    }

    [Fact]
    public void SetDisposition_WithNothingRejected_Throws()
    {
        var inspection = CreateInspection();
        var line = inspection.AddLine(Guid.NewGuid(), Guid.NewGuid(), 10m, 10m, 0m);

        Assert.Throws<InvalidOperationException>(() => line.SetDisposition(RejectedMaterialDisposition.Disposal));
    }

    [Fact]
    public void SetDisposition_ToPending_Throws()
    {
        var inspection = CreateInspection();
        var line = inspection.AddLine(Guid.NewGuid(), Guid.NewGuid(), 10m, 6m, 4m);

        Assert.Throws<ArgumentException>(() => line.SetDisposition(RejectedMaterialDisposition.Pending));
    }
}
