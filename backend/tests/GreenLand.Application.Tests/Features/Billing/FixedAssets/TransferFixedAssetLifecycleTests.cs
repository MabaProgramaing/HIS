using GreenLand.Application.Features.Billing.FixedAssets.Commands.CreateFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.TransferFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Queries.ListFixedAssets;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.FixedAssets;

/// <summary>Walks an asset's cost-center transfer -- assign, re-assign, clear -- the same after-the-
/// fact-dimension pattern <c>AssignSalespersonToTerritoryCommandHandler</c> already established,
/// plus the rejection paths (inactive cost center, disposed asset).</summary>
public class TransferFixedAssetLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _assetAccountId;
    private readonly Guid _accumulatedDepreciationAccountId;
    private readonly Guid _depreciationExpenseAccountId;

    public TransferFixedAssetLifecycleTests()
    {
        var assetAccount = Account.Create("1500", "Equipment", AccountType.Asset, isPostingAccount: true);
        var accumulatedDepreciationAccount = Account.Create("1590", "Accumulated Depreciation - Equipment", AccountType.Asset, isPostingAccount: true);
        var depreciationExpenseAccount = Account.Create("6100", "Depreciation Expense", AccountType.Expense, isPostingAccount: true);

        _fixture.DbContext.Accounts.AddRange(assetAccount, accumulatedDepreciationAccount, depreciationExpenseAccount);
        _fixture.DbContext.SaveChanges();

        _assetAccountId = assetAccount.Id;
        _accumulatedDepreciationAccountId = accumulatedDepreciationAccount.Id;
        _depreciationExpenseAccountId = depreciationExpenseAccount.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateFixedAssetCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private TransferFixedAssetCommandHandler TransferHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);
    private ListFixedAssetsQueryHandler ListHandler() => new(_fixture.DbContext);

    private async Task<Guid> CreateAssetAsync()
    {
        var result = await CreateHandler().Handle(
            new CreateFixedAssetCommand(
                "FA1", "Delivery Van", null, _assetAccountId, _accumulatedDepreciationAccountId, _depreciationExpenseAccountId,
                new DateOnly(2026, 1, 1), 12000m, 0m, 12, new DateOnly(2026, 1, 1)),
            CancellationToken.None);
        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    [Fact]
    public async Task FullLifecycle_AssignReassignAndClearCostCenter_UpdatesEachTime()
    {
        var assetId = await CreateAssetAsync();

        var warehouse = CostCenter.Create("WH1", "Warehouse");
        var office = CostCenter.Create("OFF1", "Head Office");
        _fixture.DbContext.BillingCostCenters.AddRange(warehouse, office);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var assignResult = await TransferHandler().Handle(new TransferFixedAssetCommand(assetId, warehouse.Id), CancellationToken.None);
        Assert.True(assignResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var afterAssign = (await ListHandler().Handle(new ListFixedAssetsQuery(), CancellationToken.None)).Value.Single(a => a.Id == assetId);
        Assert.Equal(warehouse.Id, afterAssign.CostCenterId);
        Assert.Equal("WH1", afterAssign.CostCenterCode);

        var reassignResult = await TransferHandler().Handle(new TransferFixedAssetCommand(assetId, office.Id), CancellationToken.None);
        Assert.True(reassignResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var afterReassign = (await ListHandler().Handle(new ListFixedAssetsQuery(), CancellationToken.None)).Value.Single(a => a.Id == assetId);
        Assert.Equal(office.Id, afterReassign.CostCenterId);
        Assert.Equal("OFF1", afterReassign.CostCenterCode);

        var clearResult = await TransferHandler().Handle(new TransferFixedAssetCommand(assetId, null), CancellationToken.None);
        Assert.True(clearResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var afterClear = (await ListHandler().Handle(new ListFixedAssetsQuery(), CancellationToken.None)).Value.Single(a => a.Id == assetId);
        Assert.Null(afterClear.CostCenterId);
        Assert.Null(afterClear.CostCenterCode);
    }

    [Fact]
    public async Task Transfer_InactiveCostCenter_ReturnsValidationError()
    {
        var assetId = await CreateAssetAsync();

        var costCenter = CostCenter.Create("WH1", "Warehouse");
        costCenter.Deactivate();
        _fixture.DbContext.BillingCostCenters.Add(costCenter);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await TransferHandler().Handle(new TransferFixedAssetCommand(assetId, costCenter.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FixedAsset.InvalidCostCenter", result.FirstError.Code);
    }

    [Fact]
    public async Task Transfer_DisposedAsset_ReturnsNotActive()
    {
        var assetId = await CreateAssetAsync();

        // Mark disposed directly via the domain method -- exercising the full DisposeFixedAsset
        // command (already covered by its own lifecycle test) isn't the point here, only that
        // Transfer rejects a non-Active asset.
        var asset = await _fixture.DbContext.FixedAssets.FindAsync(assetId);
        asset!.MarkDisposed();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await TransferHandler().Handle(new TransferFixedAssetCommand(assetId, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FixedAsset.NotActive", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
