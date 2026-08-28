using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class FixedAssetTests
{
    private static FixedAsset CreateAsset(decimal cost = 12000m, decimal residual = 0m, int usefulLifeMonths = 12) =>
        FixedAsset.Create(
            "FA1", "Delivery Van", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new DateOnly(2026, 1, 1), cost, residual, usefulLifeMonths, new DateOnly(2026, 1, 1));

    [Fact]
    public void Create_ValidAsset_SetsAllFieldsAndStartsActive()
    {
        var assetAccountId = Guid.NewGuid();
        var accumulatedDepreciationAccountId = Guid.NewGuid();
        var depreciationExpenseAccountId = Guid.NewGuid();

        var asset = FixedAsset.Create(
            "fa1", " Delivery Van ", assetAccountId, accumulatedDepreciationAccountId, depreciationExpenseAccountId,
            new DateOnly(2026, 1, 1), 12000m, 0m, 12, new DateOnly(2026, 1, 1), " SN-001 ");

        Assert.Equal("FA1", asset.Code);
        Assert.Equal("Delivery Van", asset.Name);
        Assert.Equal("SN-001", asset.SerialNumber);
        Assert.Equal(assetAccountId, asset.AssetAccountId);
        Assert.Equal(accumulatedDepreciationAccountId, asset.AccumulatedDepreciationAccountId);
        Assert.Equal(depreciationExpenseAccountId, asset.DepreciationExpenseAccountId);
        Assert.Equal(12000m, asset.AcquisitionCost);
        Assert.Equal(0m, asset.ResidualValue);
        Assert.Equal(12, asset.UsefulLifeMonths);
        Assert.Equal(DepreciationMethod.StraightLine, asset.DepreciationMethod);
        Assert.Equal(FixedAssetStatus.Active, asset.Status);
    }

    [Fact]
    public void Create_NoSerialNumber_LeavesItNull()
    {
        var asset = CreateAsset();

        Assert.Null(asset.SerialNumber);
    }

    [Fact]
    public void Create_NoSplitOrigin_LeavesItNull()
    {
        var asset = CreateAsset();

        Assert.Null(asset.SplitFromFixedAssetId);
    }

    [Fact]
    public void Create_WithSplitOrigin_SetsIt()
    {
        var originalAssetId = Guid.NewGuid();

        var asset = FixedAsset.Create(
            "FA2", "Delivery Van (Chassis)", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new DateOnly(2026, 1, 1), 7000m, 0m, 12, new DateOnly(2026, 1, 1),
            splitFromFixedAssetId: originalAssetId);

        Assert.Equal(originalAssetId, asset.SplitFromFixedAssetId);
    }

    [Fact]
    public void Create_EmptyCode_Throws() =>
        Assert.Throws<ArgumentException>(() => FixedAsset.Create(
            "", "Delivery Van", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new DateOnly(2026, 1, 1), 12000m, 0m, 12, new DateOnly(2026, 1, 1)));

    [Fact]
    public void Create_EmptyName_Throws() =>
        Assert.Throws<ArgumentException>(() => FixedAsset.Create(
            "FA1", "", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new DateOnly(2026, 1, 1), 12000m, 0m, 12, new DateOnly(2026, 1, 1)));

    [Fact]
    public void Create_EmptyAssetAccountId_Throws() =>
        Assert.Throws<ArgumentException>(() => FixedAsset.Create(
            "FA1", "Delivery Van", Guid.Empty, Guid.NewGuid(), Guid.NewGuid(),
            new DateOnly(2026, 1, 1), 12000m, 0m, 12, new DateOnly(2026, 1, 1)));

    [Fact]
    public void Create_ZeroAcquisitionCost_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => FixedAsset.Create(
            "FA1", "Delivery Van", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new DateOnly(2026, 1, 1), 0m, 0m, 12, new DateOnly(2026, 1, 1)));

    [Fact]
    public void Create_NegativeResidualValue_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => FixedAsset.Create(
            "FA1", "Delivery Van", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new DateOnly(2026, 1, 1), 12000m, -1m, 12, new DateOnly(2026, 1, 1)));

    [Fact]
    public void Create_ResidualValueEqualToAcquisitionCost_Throws() =>
        Assert.Throws<ArgumentException>(() => FixedAsset.Create(
            "FA1", "Delivery Van", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new DateOnly(2026, 1, 1), 12000m, 12000m, 12, new DateOnly(2026, 1, 1)));

    [Fact]
    public void Create_ZeroUsefulLifeMonths_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => FixedAsset.Create(
            "FA1", "Delivery Van", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new DateOnly(2026, 1, 1), 12000m, 0m, 0, new DateOnly(2026, 1, 1)));

    [Fact]
    public void Create_DepreciationStartBeforeAcquisitionDate_Throws() =>
        Assert.Throws<ArgumentException>(() => FixedAsset.Create(
            "FA1", "Delivery Van", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new DateOnly(2026, 1, 15), 12000m, 0m, 12, new DateOnly(2026, 1, 1)));

    [Fact]
    public void MonthlyDepreciationAmount_EvenlyDivisible_ReturnsExactMonthlyShare()
    {
        var asset = CreateAsset(cost: 12000m, residual: 0m, usefulLifeMonths: 12);

        Assert.Equal(1000m, asset.MonthlyDepreciationAmount);
    }

    [Fact]
    public void MonthlyDepreciationAmount_WithResidualValue_ExcludesResidualFromBase()
    {
        var asset = CreateAsset(cost: 11000m, residual: 2000m, usefulLifeMonths: 9);

        Assert.Equal(1000m, asset.MonthlyDepreciationAmount);
    }

    [Fact]
    public void MarkDisposed_ActiveAsset_SetsStatusDisposed()
    {
        var asset = CreateAsset();

        asset.MarkDisposed();

        Assert.Equal(FixedAssetStatus.Disposed, asset.Status);
    }

    [Fact]
    public void MarkDisposed_AlreadyDisposedAsset_Throws()
    {
        var asset = CreateAsset();
        asset.MarkDisposed();

        Assert.Throws<InvalidOperationException>(() => asset.MarkDisposed());
    }

    [Fact]
    public void MarkMergedInto_ActiveAsset_SetsStatusDisposedAndRecordsTarget()
    {
        var asset = CreateAsset();
        var targetId = Guid.NewGuid();

        asset.MarkMergedInto(targetId);

        Assert.Equal(FixedAssetStatus.Disposed, asset.Status);
        Assert.Equal(targetId, asset.MergedIntoFixedAssetId);
    }

    [Fact]
    public void MarkMergedInto_AlreadyDisposedAsset_Throws()
    {
        var asset = CreateAsset();
        asset.MarkDisposed();

        Assert.Throws<InvalidOperationException>(() => asset.MarkMergedInto(Guid.NewGuid()));
    }

    [Fact]
    public void Create_LeavesCostCenterIdNull()
    {
        var asset = CreateAsset();

        Assert.Null(asset.CostCenterId);
    }

    [Fact]
    public void TransferToCostCenter_SetsCostCenterId()
    {
        var asset = CreateAsset();
        var costCenterId = Guid.NewGuid();

        asset.TransferToCostCenter(costCenterId);

        Assert.Equal(costCenterId, asset.CostCenterId);
    }

    [Fact]
    public void TransferToCostCenter_Null_ClearsCostCenterId()
    {
        var asset = CreateAsset();
        asset.TransferToCostCenter(Guid.NewGuid());

        asset.TransferToCostCenter(null);

        Assert.Null(asset.CostCenterId);
    }

    [Fact]
    public void Revalue_PositiveAdjustment_IncreasesAcquisitionCost()
    {
        var asset = CreateAsset(cost: 12000m);

        asset.Revalue(3000m);

        Assert.Equal(15000m, asset.AcquisitionCost);
    }

    [Fact]
    public void Revalue_NegativeAdjustment_DecreasesAcquisitionCost()
    {
        var asset = CreateAsset(cost: 12000m);

        asset.Revalue(-2000m);

        Assert.Equal(10000m, asset.AcquisitionCost);
    }

    [Fact]
    public void Revalue_ChangesMonthlyDepreciationAmountGoingForward()
    {
        var asset = CreateAsset(cost: 12000m, residual: 0m, usefulLifeMonths: 12); // 1000/month

        asset.Revalue(1200m); // new cost 13200

        Assert.Equal(1100m, asset.MonthlyDepreciationAmount); // 13200 / 12
    }

    [Fact]
    public void Revalue_ZeroAdjustment_Throws()
    {
        var asset = CreateAsset();

        Assert.Throws<ArgumentOutOfRangeException>(() => asset.Revalue(0m));
    }

    [Fact]
    public void Revalue_WouldDropAtOrBelowResidualValue_Throws()
    {
        var asset = CreateAsset(cost: 12000m, residual: 2000m);

        Assert.Throws<ArgumentException>(() => asset.Revalue(-10000m)); // new cost 2000, equals residual
    }

    [Fact]
    public void Revalue_DisposedAsset_Throws()
    {
        var asset = CreateAsset();
        asset.MarkDisposed();

        Assert.Throws<InvalidOperationException>(() => asset.Revalue(1000m));
    }
}
