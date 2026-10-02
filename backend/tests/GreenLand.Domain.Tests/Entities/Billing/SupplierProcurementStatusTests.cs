using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class SupplierProcurementStatusTests
{
    private static Supplier NewSupplier() => Supplier.Create("SUP-1", "Acme", null, 30);

    [Fact]
    public void ANewSupplier_IsApproved_SoIntroducingTheControlChangesNothing()
    {
        var supplier = NewSupplier();

        Assert.Equal(SupplierProcurementStatus.Approved, supplier.ProcurementStatus);
        Assert.Null(supplier.ProcurementStatusReason);
        Assert.True(supplier.CanTransact);
    }

    [Theory]
    [InlineData(SupplierProcurementStatus.OnHold)]
    [InlineData(SupplierProcurementStatus.Blacklisted)]
    public void HoldingOrBlacklisting_RecordsTheReasonAndStopsTransactions(SupplierProcurementStatus status)
    {
        var supplier = NewSupplier();
        var at = new DateTimeOffset(2026, 9, 21, 9, 0, 0, TimeSpan.Zero);

        supplier.SetProcurementStatus(status, "  audit finding  ", at);

        Assert.Equal(status, supplier.ProcurementStatus);
        Assert.Equal("audit finding", supplier.ProcurementStatusReason);
        Assert.Equal(at, supplier.ProcurementStatusChangedAt);
        Assert.False(supplier.CanTransact);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void HoldingWithoutAReason_Throws(string? reason)
    {
        Assert.Throws<ArgumentException>(() =>
            NewSupplier().SetProcurementStatus(SupplierProcurementStatus.OnHold, reason, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void ReApproving_ClearsTheReason()
    {
        var supplier = NewSupplier();
        supplier.SetProcurementStatus(SupplierProcurementStatus.Blacklisted, "fraud", DateTimeOffset.UtcNow);

        supplier.SetProcurementStatus(SupplierProcurementStatus.Approved, "ignored", DateTimeOffset.UtcNow);

        Assert.Equal(SupplierProcurementStatus.Approved, supplier.ProcurementStatus);
        Assert.Null(supplier.ProcurementStatusReason);
        Assert.True(supplier.CanTransact);
    }

    [Fact]
    public void ADeactivatedSupplier_CannotTransact_EvenIfApproved()
    {
        var supplier = NewSupplier();
        supplier.Deactivate();

        Assert.False(supplier.CanTransact);
    }

    [Fact]
    public void AnUnknownStatus_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NewSupplier().SetProcurementStatus((SupplierProcurementStatus)99, "x", DateTimeOffset.UtcNow));
    }
}
