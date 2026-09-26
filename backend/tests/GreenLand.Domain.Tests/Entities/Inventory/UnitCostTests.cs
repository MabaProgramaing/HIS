using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

public class UnitCostTests
{
    [Fact]
    public void PurchaseOrder_AddLine_WithPositiveUnitCost_Succeeds()
    {
        var po = PurchaseOrder.Create("PO-1", Guid.NewGuid(), Guid.NewGuid());

        po.AddLine(Guid.NewGuid(), 10m, unitCost: 5.5m);

        Assert.Equal(5.5m, po.Lines.First().UnitCost);
    }

    [Fact]
    public void PurchaseOrder_AddLine_WithNullUnitCost_Succeeds()
    {
        var po = PurchaseOrder.Create("PO-1", Guid.NewGuid(), Guid.NewGuid());

        po.AddLine(Guid.NewGuid(), 10m);

        Assert.Null(po.Lines.First().UnitCost);
    }

    [Fact]
    public void PurchaseOrder_AddLine_WithZeroUnitCost_Succeeds()
    {
        var po = PurchaseOrder.Create("PO-1", Guid.NewGuid(), Guid.NewGuid());

        po.AddLine(Guid.NewGuid(), 10m, unitCost: 0m);

        Assert.Equal(0m, po.Lines.First().UnitCost);
    }

    [Fact]
    public void PurchaseOrder_AddLine_WithNegativeUnitCost_Throws()
    {
        var po = PurchaseOrder.Create("PO-1", Guid.NewGuid(), Guid.NewGuid());

        Assert.Throws<ArgumentOutOfRangeException>(() => po.AddLine(Guid.NewGuid(), 10m, unitCost: -1m));
    }

    [Fact]
    public void GoodsReceipt_AddLine_WithPositiveUnitCost_Succeeds()
    {
        var receipt = GoodsReceipt.Create(_ => "GRN-1", Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow);

        receipt.AddLine(Guid.NewGuid(), Guid.NewGuid(), 10m, unitCost: 3.25m);

        Assert.Equal(3.25m, receipt.Lines.First().UnitCost);
    }

    [Fact]
    public void GoodsReceipt_AddLine_WithNullUnitCost_Succeeds()
    {
        var receipt = GoodsReceipt.Create(_ => "GRN-1", Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow);

        receipt.AddLine(Guid.NewGuid(), Guid.NewGuid(), 10m);

        Assert.Null(receipt.Lines.First().UnitCost);
    }

    [Fact]
    public void GoodsReceipt_AddLine_WithNegativeUnitCost_Throws()
    {
        var receipt = GoodsReceipt.Create(_ => "GRN-1", Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => receipt.AddLine(Guid.NewGuid(), Guid.NewGuid(), 10m, unitCost: -0.01m));
    }
}
