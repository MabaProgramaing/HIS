using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

public class GoodsReceiptTests
{
    private static readonly Guid PurchaseOrderId = Guid.NewGuid();

    private static GoodsReceipt CreateReceipt(string? referenceNumber = null) =>
        GoodsReceipt.Create(id => $"GRN-{id}", PurchaseOrderId, DateTimeOffset.UtcNow, referenceNumber);

    [Fact]
    public void Create_ValidInput_StartsPostedWithNoLines()
    {
        var receipt = CreateReceipt();

        Assert.Equal(GoodsReceiptStatus.Posted, receipt.Status);
        Assert.Empty(receipt.Lines);
    }

    [Fact]
    public void Void_WhenPosted_TransitionsToVoided()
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
            GoodsReceipt.Create(id => $"GRN-{id}", Guid.Empty, DateTimeOffset.UtcNow));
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
}
