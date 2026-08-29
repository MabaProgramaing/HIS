using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

public class InventoryTransactionTests
{
    [Theory]
    [InlineData(InventoryTransactionType.OpeningBalance, true)]
    [InlineData(InventoryTransactionType.Receipt, true)]
    [InlineData(InventoryTransactionType.PositiveAdjustment, true)]
    [InlineData(InventoryTransactionType.Issue, false)]
    [InlineData(InventoryTransactionType.NegativeAdjustment, false)]
    public void IsInbound_ClassifiesEveryTransactionTypeCorrectly(InventoryTransactionType type, bool expectedInbound)
    {
        Assert.Equal(expectedInbound, InventoryTransaction.IsInbound(type));
    }

    [Fact]
    public void Create_WithValidData_SetsAllProperties()
    {
        var itemId = Guid.NewGuid();
        var warehouseId = Guid.NewGuid();
        var locationId = Guid.NewGuid();

        var transaction = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, itemId, warehouseId, 10m, locationId, "PO-001", "restock");

        Assert.Equal(InventoryTransactionType.Receipt, transaction.Type);
        Assert.Equal(itemId, transaction.ItemId);
        Assert.Equal(warehouseId, transaction.WarehouseId);
        Assert.Equal(locationId, transaction.LocationId);
        Assert.Equal(10m, transaction.Quantity);
        Assert.Equal("PO-001", transaction.ReferenceNumber);
        Assert.Equal("restock", transaction.ReasonCode);
        Assert.Null(transaction.ReversalOfTransactionId);
    }

    [Fact]
    public void Create_WithZeroQuantity_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            InventoryTransaction.Create(InventoryTransactionType.Receipt, Guid.NewGuid(), Guid.NewGuid(), 0m));
    }

    [Fact]
    public void Create_WithNegativeQuantity_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            InventoryTransaction.Create(InventoryTransactionType.Receipt, Guid.NewGuid(), Guid.NewGuid(), -5m));
    }

    [Fact]
    public void Create_WithEmptyItemId_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            InventoryTransaction.Create(InventoryTransactionType.Receipt, Guid.Empty, Guid.NewGuid(), 1m));
    }

    [Fact]
    public void Create_WithEmptyWarehouseId_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            InventoryTransaction.Create(InventoryTransactionType.Receipt, Guid.NewGuid(), Guid.Empty, 1m));
    }

    [Fact]
    public void Create_AsReversal_LinksBackToOriginalTransaction()
    {
        var originalId = Guid.NewGuid();

        var reversal = InventoryTransaction.Create(
            InventoryTransactionType.NegativeAdjustment,
            Guid.NewGuid(),
            Guid.NewGuid(),
            5m,
            reversalOfTransactionId: originalId);

        Assert.Equal(originalId, reversal.ReversalOfTransactionId);
    }

    [Fact]
    public void Create_WithLotNumberAndExpiryDate_SetsBothProperties()
    {
        var expiryDate = new DateOnly(2027, 6, 30);

        var transaction = InventoryTransaction.Create(
            InventoryTransactionType.Receipt,
            Guid.NewGuid(),
            Guid.NewGuid(),
            10m,
            lotNumber: "  LOT-001  ",
            expiryDate: expiryDate);

        Assert.Equal("LOT-001", transaction.LotNumber);
        Assert.Equal(expiryDate, transaction.ExpiryDate);
    }

    [Fact]
    public void Create_WithoutLotOrExpiry_LeavesBothNull()
    {
        var transaction = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, Guid.NewGuid(), Guid.NewGuid(), 10m);

        Assert.Null(transaction.LotNumber);
        Assert.Null(transaction.ExpiryDate);
    }

    [Fact]
    public void Create_WithWhitespaceLotNumber_NormalizesToNull()
    {
        var transaction = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, Guid.NewGuid(), Guid.NewGuid(), 10m, lotNumber: "   ");

        Assert.Null(transaction.LotNumber);
    }

    // ---- Cost basis (spec §25.2) ---------------------------------------------------------------

    [Fact]
    public void ANewTransaction_CarriesNoCostUntilOneIsStamped()
    {
        var tx = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, Guid.NewGuid(), Guid.NewGuid(), 10m);

        // Null is "not known", not zero. A report that read it as zero would silently understate stock.
        Assert.Null(tx.UnitCost);
        Assert.Null(tx.TotalCost);
        Assert.Null(tx.CostMethod);
    }

    [Fact]
    public void ApplyCost_ExtendsTheUnitCostOverTheQuantity()
    {
        var tx = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, Guid.NewGuid(), Guid.NewGuid(), 10m);

        tx.ApplyCost(2.5m, CostMethod.ReceiptCost);

        Assert.Equal(2.5m, tx.UnitCost);
        Assert.Equal(25m, tx.TotalCost);
        Assert.Equal(CostMethod.ReceiptCost, tx.CostMethod);
    }

    [Fact]
    public void ApplyCost_RefusesToRevalueARowThatIsAlreadyCosted()
    {
        // The ledger is append-only. A cost that could be revised later is not evidence of anything.
        var tx = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, Guid.NewGuid(), Guid.NewGuid(), 10m);
        tx.ApplyCost(2m, CostMethod.ReceiptCost);

        Assert.Throws<InvalidOperationException>(() => tx.ApplyCost(3m, CostMethod.WeightedAverage));
    }

    [Fact]
    public void ApplyCost_RejectsANegativeUnitCost()
    {
        var tx = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, Guid.NewGuid(), Guid.NewGuid(), 10m);

        Assert.Throws<ArgumentOutOfRangeException>(() => tx.ApplyCost(-1m, CostMethod.ReceiptCost));
    }
}
