using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

public class SupplierReturnTests
{
    private static readonly Guid SupplierId = Guid.NewGuid();
    private static readonly Guid WarehouseId = Guid.NewGuid();

    private static SupplierReturn CreateReturn() =>
        SupplierReturn.Create(id => $"SRN-{id}", SupplierId, WarehouseId, SupplierReturnReason.QualityRejection);

    [Fact]
    public void Create_ValidInput_StartsDraft()
    {
        var supplierReturn = CreateReturn();

        Assert.Equal(SupplierReturnStatus.Draft, supplierReturn.Status);
        Assert.Empty(supplierReturn.Lines);
        Assert.Null(supplierReturn.CompletedAt);
    }

    [Fact]
    public void Create_EmptySupplier_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            SupplierReturn.Create(id => $"SRN-{id}", Guid.Empty, WarehouseId, SupplierReturnReason.Damage));
    }

    [Fact]
    public void AddLine_DefaultsToTheStatusItIsHeldIn()
    {
        var supplierReturn = CreateReturn();

        var line = supplierReturn.AddLine(Guid.NewGuid(), 5m, StockStatus.Rejected);

        Assert.Equal(StockStatus.Rejected, line.FromStatus);
        Assert.Equal(5m, supplierReturn.TotalQuantity);
    }

    [Fact]
    public void TotalValue_IsNullWhenNoLineCarriesCost()
    {
        var supplierReturn = CreateReturn();
        supplierReturn.AddLine(Guid.NewGuid(), 5m, StockStatus.Rejected);

        Assert.Null(supplierReturn.TotalValue);
    }

    [Fact]
    public void TotalValue_SumsPricedLines()
    {
        var supplierReturn = CreateReturn();
        supplierReturn.AddLine(Guid.NewGuid(), 4m, StockStatus.Rejected, unitCost: 2.5m);
        supplierReturn.AddLine(Guid.NewGuid(), 2m, StockStatus.Quarantine, unitCost: 3m);

        Assert.Equal(16m, supplierReturn.TotalValue);
    }

    [Fact]
    public void AddLine_NonPositiveQuantity_Throws()
    {
        var supplierReturn = CreateReturn();

        Assert.Throws<ArgumentOutOfRangeException>(() => supplierReturn.AddLine(Guid.NewGuid(), 0m, StockStatus.Rejected));
    }

    [Fact]
    public void Complete_WithNoLines_Throws()
    {
        var supplierReturn = CreateReturn();

        Assert.Throws<InvalidOperationException>(() => supplierReturn.Complete(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Complete_SetsCompletionAndStatus()
    {
        var supplierReturn = CreateReturn();
        supplierReturn.AddLine(Guid.NewGuid(), 5m, StockStatus.Rejected);
        var completedBy = Guid.NewGuid();

        supplierReturn.Complete(completedBy, DateTimeOffset.UtcNow);

        Assert.Equal(SupplierReturnStatus.Completed, supplierReturn.Status);
        Assert.Equal(completedBy, supplierReturn.CompletedByUserId);
        Assert.NotNull(supplierReturn.CompletedAt);
    }

    [Fact]
    public void AddLine_AfterCompletion_Throws()
    {
        var supplierReturn = CreateReturn();
        supplierReturn.AddLine(Guid.NewGuid(), 5m, StockStatus.Rejected);
        supplierReturn.Complete(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => supplierReturn.AddLine(Guid.NewGuid(), 1m, StockStatus.Rejected));
    }

    [Fact]
    public void Cancel_CompletedReturn_Throws()
    {
        var supplierReturn = CreateReturn();
        supplierReturn.AddLine(Guid.NewGuid(), 5m, StockStatus.Rejected);
        supplierReturn.Complete(Guid.NewGuid(), DateTimeOffset.UtcNow);

        // The stock has physically left; correcting that means receiving it back, not erasing it.
        Assert.Throws<InvalidOperationException>(() => supplierReturn.Cancel());
    }

    [Fact]
    public void Cancel_DraftReturn_Succeeds()
    {
        var supplierReturn = CreateReturn();

        supplierReturn.Cancel();

        Assert.Equal(SupplierReturnStatus.Cancelled, supplierReturn.Status);
    }

    [Fact]
    public void Complete_CancelledReturn_Throws()
    {
        var supplierReturn = CreateReturn();
        supplierReturn.AddLine(Guid.NewGuid(), 5m, StockStatus.Rejected);
        supplierReturn.Cancel();

        Assert.Throws<InvalidOperationException>(() => supplierReturn.Complete(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }
}
