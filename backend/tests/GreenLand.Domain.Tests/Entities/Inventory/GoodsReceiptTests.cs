using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

public class GoodsReceiptTests
{
    private static readonly Guid PurchaseOrderId = Guid.NewGuid();

    private static readonly Guid WarehouseId = Guid.NewGuid();

    private static GoodsReceipt CreateReceipt(string? referenceNumber = null) =>
        GoodsReceipt.Create(id => $"GRN-{id}", PurchaseOrderId, WarehouseId, DateTimeOffset.UtcNow, referenceNumber);

    [Fact]
    public void Create_ValidInput_StartsPendingInspectionWithNoLines()
    {
        var receipt = CreateReceipt();

        Assert.Equal(GoodsReceiptStatus.PendingInspection, receipt.Status);
        Assert.Empty(receipt.Lines);
        Assert.Empty(receipt.Discrepancies);
    }

    [Fact]
    public void Void_WhenPending_TransitionsToVoided()
    {
        var receipt = CreateReceipt();

        receipt.Void();

        Assert.Equal(GoodsReceiptStatus.Voided, receipt.Status);
    }

    [Fact]
    public void Void_WhenAlreadyVoided_Throws()
    {
        var receipt = CreateReceipt();
        receipt.Void();

        Assert.Throws<InvalidOperationException>(() => receipt.Void());
    }

    [Fact]
    public void Create_EmptyPurchaseOrderId_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            GoodsReceipt.Create(id => $"GRN-{id}", Guid.Empty, WarehouseId, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void AddLine_ValidInput_AddsLine()
    {
        var receipt = CreateReceipt();
        var poLineId = Guid.NewGuid();
        var itemId = Guid.NewGuid();

        receipt.AddLine(poLineId, itemId, 5m);

        Assert.Single(receipt.Lines);
        Assert.Equal(itemId, receipt.Lines.First().ItemId);
        Assert.Equal(5m, receipt.Lines.First().Quantity);
    }

    [Fact]
    public void AddLine_DefaultsToPendingInspection()
    {
        var receipt = CreateReceipt();

        receipt.AddLine(Guid.NewGuid(), Guid.NewGuid(), 5m);

        Assert.Equal(StockStatus.PendingInspection, receipt.Lines.First().ReceivedIntoStatus);
    }

    [Fact]
    public void AddLine_SamePurchaseOrderLineTwice_RecordsBothBatches()
    {
        var receipt = CreateReceipt();
        var poLineId = Guid.NewGuid();
        var itemId = Guid.NewGuid();

        receipt.AddLine(poLineId, itemId, 4m, lotNumber: "LOT-A", expiryDate: new DateOnly(2027, 1, 31));
        receipt.AddLine(poLineId, itemId, 6m, lotNumber: "LOT-B", expiryDate: new DateOnly(2027, 7, 31));

        Assert.Equal(2, receipt.Lines.Count);
        Assert.Equal(10m, receipt.TotalReceivedQuantity);
        Assert.Equal(["LOT-A", "LOT-B"], receipt.Lines.Select(l => l.LotNumber));
    }

    [Fact]
    public void AddLine_ManufacturingDateAfterExpiry_Throws()
    {
        var receipt = CreateReceipt();

        Assert.Throws<ArgumentException>(() => receipt.AddLine(
            Guid.NewGuid(), Guid.NewGuid(), 1m,
            expiryDate: new DateOnly(2027, 1, 1), manufacturingDate: new DateOnly(2027, 6, 1)));
    }

    [Fact]
    public void AddDiscrepancy_RecordsItAsPendingAndFlagsTheReceipt()
    {
        var receipt = CreateReceipt();
        var line = receipt.AddLine(Guid.NewGuid(), Guid.NewGuid(), 10m);

        receipt.AddDiscrepancy(line.Id, ReceiptDiscrepancyType.ShortQuantity, "Two units missing.", expectedQuantity: 12m, actualQuantity: 10m);

        var discrepancy = Assert.Single(receipt.Discrepancies);
        Assert.Equal(ReceiptDiscrepancyResolution.Pending, discrepancy.Resolution);
        Assert.True(receipt.HasOpenDiscrepancies);
    }

    [Fact]
    public void AddDiscrepancy_ForALineNotOnThisReceipt_Throws()
    {
        var receipt = CreateReceipt();

        Assert.Throws<ArgumentException>(() => receipt.AddDiscrepancy(
            Guid.NewGuid(), ReceiptDiscrepancyType.ShortQuantity, "Two units missing."));
    }

    [Fact]
    public void Resolve_ClosesTheDiscrepancy()
    {
        var receipt = CreateReceipt();
        receipt.AddDiscrepancy(null, ReceiptDiscrepancyType.DocumentationMissing, "No delivery note.");
        var discrepancy = receipt.Discrepancies.First();

        discrepancy.Resolve(ReceiptDiscrepancyResolution.AcceptedAsIs, "Note faxed later.", Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Equal(ReceiptDiscrepancyResolution.AcceptedAsIs, discrepancy.Resolution);
        Assert.False(receipt.HasOpenDiscrepancies);
    }

    [Fact]
    public void Resolve_WhenAlreadyResolved_Throws()
    {
        var receipt = CreateReceipt();
        receipt.AddDiscrepancy(null, ReceiptDiscrepancyType.DocumentationMissing, "No delivery note.");
        var discrepancy = receipt.Discrepancies.First();
        discrepancy.Resolve(ReceiptDiscrepancyResolution.AcceptedAsIs, null, null, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() =>
            discrepancy.Resolve(ReceiptDiscrepancyResolution.Rejected, null, null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Resolve_ToPending_Throws()
    {
        var receipt = CreateReceipt();
        receipt.AddDiscrepancy(null, ReceiptDiscrepancyType.DocumentationMissing, "No delivery note.");

        Assert.Throws<ArgumentException>(() => receipt.Discrepancies.First()
            .Resolve(ReceiptDiscrepancyResolution.Pending, null, null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void RecordInspection_PartialThenFull_WalksTheStatus()
    {
        var receipt = CreateReceipt();

        receipt.RecordInspection(allLinesInspected: false);
        Assert.Equal(GoodsReceiptStatus.PartiallyInspected, receipt.Status);

        receipt.RecordInspection(allLinesInspected: true);
        Assert.Equal(GoodsReceiptStatus.Inspected, receipt.Status);
    }

    /// <summary>
    /// Whether inspected stock is still reversible is a ledger fact, not a status fact, so the
    /// entity no longer refuses on status alone -- the handler checks the balances. What stays
    /// refused here is the receipt that is already void.
    /// </summary>
    [Fact]
    public void Void_WhenFullyInspected_IsAllowed()
    {
        var receipt = CreateReceipt();
        receipt.RecordInspection(allLinesInspected: true);

        receipt.Void();

        Assert.Equal(GoodsReceiptStatus.Voided, receipt.Status);
    }

    [Fact]
    public void RecordInspection_WhenVoided_Throws()
    {
        var receipt = CreateReceipt();
        receipt.Void();

        Assert.Throws<InvalidOperationException>(() => receipt.RecordInspection(allLinesInspected: true));
    }
}
