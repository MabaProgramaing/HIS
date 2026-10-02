using GreenLand.Application.Features.Billing.FixedAssets.Commands.CreateFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.DisposeFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.RunDepreciation;
using GreenLand.Application.Features.Billing.FixedAssets.Queries.ListDepreciationEntries;
using GreenLand.Application.Features.Billing.FixedAssets.Queries.ListFixedAssets;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.FixedAssets;

/// <summary>Walks a real asset from registration through two depreciation runs (the second clamped
/// to the residual value, since 11000/9 doesn't divide evenly across three periods) to disposal,
/// checking the exact JE debit/credit amounts and derived NetBookValue/AccumulatedDepreciation at
/// each step -- the same "prove the arithmetic for real" bar this session's other ledger-shaped
/// slices set.</summary>
public class FixedAssetLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _assetAccountId;
    private readonly Guid _accumulatedDepreciationAccountId;
    private readonly Guid _depreciationExpenseAccountId;
    private readonly Guid _lossOnDisposalAccountId;

    public FixedAssetLifecycleTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var assetAccount = Account.Create("1500", "Equipment", AccountType.Asset, isPostingAccount: true);
        var accumulatedDepreciationAccount = Account.Create("1590", "Accumulated Depreciation - Equipment", AccountType.Asset, isPostingAccount: true);
        var depreciationExpenseAccount = Account.Create("6100", "Depreciation Expense", AccountType.Expense, isPostingAccount: true);
        var lossOnDisposalAccount = Account.Create("6900", "Loss on Disposal of Assets", AccountType.Expense, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(assetAccount, accumulatedDepreciationAccount, depreciationExpenseAccount, lossOnDisposalAccount);
        _fixture.DbContext.SaveChanges();

        _fiscalPeriodId = january.Id;
        _assetAccountId = assetAccount.Id;
        _accumulatedDepreciationAccountId = accumulatedDepreciationAccount.Id;
        _depreciationExpenseAccountId = depreciationExpenseAccount.Id;
        _lossOnDisposalAccountId = lossOnDisposalAccount.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateFixedAssetCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private RunDepreciationCommandHandler DepreciationHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private DisposeFixedAssetCommandHandler DisposeHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private ListFixedAssetsQueryHandler ListHandler() => new(_fixture.DbContext);
    private ListDepreciationEntriesQueryHandler ListEntriesHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task FullLifecycle_CreateDepreciateDispose_TracksBalancesAndPostsCorrectly()
    {
        // 1. Register: no Journal Entry posted, acquisition assumed already recorded elsewhere.
        var createResult = await CreateHandler().Handle(
            new CreateFixedAssetCommand(
                "FA1", "Delivery Van", "SN-001", _assetAccountId, _accumulatedDepreciationAccountId, _depreciationExpenseAccountId,
                new DateOnly(2026, 1, 1), 11000m, 2000m, 9, new DateOnly(2026, 1, 1)),
            CancellationToken.None);
        Assert.True(createResult.IsSuccess);
        var assetId = createResult.Value;
        Assert.Equal(0, await _fixture.DbContext.JournalEntries.CountAsync());
        _fixture.DbContext.ChangeTracker.Clear();

        // 2. First depreciation run: (11000 - 2000) / 9 = 1000 exactly.
        var run1 = await DepreciationHandler().Handle(new RunDepreciationCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 31)), CancellationToken.None);
        Assert.True(run1.IsSuccess);

        var run1Entry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.SourceType == "Depreciation");
        Assert.Equal(run1Entry.Id, run1.Value); // the command must return the actual posted journal entry's id, not the ledger row's own id
        Assert.Equal(1000m, run1Entry.Lines.Single(l => l.AccountId == _depreciationExpenseAccountId).DebitAmount);
        Assert.Equal(1000m, run1Entry.Lines.Single(l => l.AccountId == _accumulatedDepreciationAccountId).CreditAmount);

        var afterRun1 = (await ListHandler().Handle(new ListFixedAssetsQuery(), CancellationToken.None)).Value.Single(a => a.Id == assetId);
        Assert.Equal(1000m, afterRun1.AccumulatedDepreciation);
        Assert.Equal(10000m, afterRun1.NetBookValue);

        // 3. Re-running the same period is blocked.
        var duplicateRun = await DepreciationHandler().Handle(new RunDepreciationCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 31)), CancellationToken.None);
        Assert.True(duplicateRun.IsFailure);
        Assert.Equal("Depreciation.AlreadyRun", duplicateRun.FirstError.Code);

        // 4. Simulate 8 more periods having already run, leaving only 0m remaining above residual
        //    value, forcing the 9th run's amount to clamp instead of overshoot past the residual.
        for (var period = 2; period <= 8; period++)
        {
            await DepreciationHandler().Handle(new RunDepreciationCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 31).AddMonths(period - 1)), CancellationToken.None);
        }

        var accumulatedBeforeLast = await _fixture.DbContext.DepreciationEntries.Where(e => e.FixedAssetId == assetId).SumAsync(e => e.Amount);
        Assert.Equal(8000m, accumulatedBeforeLast);

        var lastRun = await DepreciationHandler().Handle(new RunDepreciationCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 31).AddMonths(8)), CancellationToken.None);
        Assert.True(lastRun.IsSuccess);

        var afterLastRun = (await ListHandler().Handle(new ListFixedAssetsQuery(), CancellationToken.None)).Value.Single(a => a.Id == assetId);
        Assert.Equal(9000m, afterLastRun.AccumulatedDepreciation); // clamped: only 1000 left above the 2000 residual, not another full 1000.
        Assert.Equal(2000m, afterLastRun.NetBookValue);

        // 5. Fully depreciated -- no further run is allowed.
        var overRun = await DepreciationHandler().Handle(new RunDepreciationCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 10, 31)), CancellationToken.None);
        Assert.True(overRun.IsFailure);
        Assert.Equal("Depreciation.FullyDepreciated", overRun.FirstError.Code);

        var entries = (await ListEntriesHandler().Handle(new ListDepreciationEntriesQuery(assetId), CancellationToken.None)).Value;
        Assert.Equal(9, entries.Count);

        // 6. Dispose: Dr Accumulated Depreciation 9000, Dr Loss on Disposal 2000 (remaining NBV), Cr Equipment 11000.
        var disposeResult = await DisposeHandler().Handle(
            new DisposeFixedAssetCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 10, 15), _lossOnDisposalAccountId, null), CancellationToken.None);
        Assert.True(disposeResult.IsSuccess);

        var disposalEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.SourceType == "FixedAssetDisposal");
        Assert.Equal(9000m, disposalEntry.Lines.Single(l => l.AccountId == _accumulatedDepreciationAccountId).DebitAmount);
        Assert.Equal(2000m, disposalEntry.Lines.Single(l => l.AccountId == _lossOnDisposalAccountId).DebitAmount);
        Assert.Equal(11000m, disposalEntry.Lines.Single(l => l.AccountId == _assetAccountId).CreditAmount);

        var disposedAsset = await _fixture.DbContext.FixedAssets.FirstAsync(a => a.Id == assetId);
        Assert.Equal(FixedAssetStatus.Disposed, disposedAsset.Status);

        // 7. Disposing an already-disposed asset is blocked.
        var redispose = await DisposeHandler().Handle(
            new DisposeFixedAssetCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 10, 16), _lossOnDisposalAccountId, null), CancellationToken.None);
        Assert.True(redispose.IsFailure);
        Assert.Equal("FixedAsset.NotActive", redispose.FirstError.Code);

        // 8. Depreciating a disposed asset is also blocked.
        var depreciateDisposed = await DepreciationHandler().Handle(
            new RunDepreciationCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 11, 30)), CancellationToken.None);
        Assert.True(depreciateDisposed.IsFailure);
        Assert.Equal("Depreciation.AssetNotActive", depreciateDisposed.FirstError.Code);
    }

    [Fact]
    public async Task CreateFixedAsset_DuplicateCode_ReturnsConflict()
    {
        var command = new CreateFixedAssetCommand(
            "FA1", "Delivery Van", null, _assetAccountId, _accumulatedDepreciationAccountId, _depreciationExpenseAccountId,
            new DateOnly(2026, 1, 1), 11000m, 2000m, 9, new DateOnly(2026, 1, 1));

        var first = await CreateHandler().Handle(command, CancellationToken.None);
        Assert.True(first.IsSuccess);

        var second = await CreateHandler().Handle(command with { }, CancellationToken.None);
        Assert.True(second.IsFailure);
        Assert.Equal("FixedAsset.CodeTaken", second.FirstError.Code);
    }

    [Fact]
    public async Task CreateFixedAsset_InactivePostingAccount_ReturnsValidationError()
    {
        var inactiveAccount = Account.Create("1600", "Retired Account", AccountType.Asset, isPostingAccount: true);
        inactiveAccount.Deactivate();
        _fixture.DbContext.Accounts.Add(inactiveAccount);
        await _fixture.DbContext.SaveChangesAsync();

        var result = await CreateHandler().Handle(
            new CreateFixedAssetCommand(
                "FA2", "Old Forklift", null, inactiveAccount.Id, _accumulatedDepreciationAccountId, _depreciationExpenseAccountId,
                new DateOnly(2026, 1, 1), 5000m, 0m, 5, new DateOnly(2026, 1, 1)),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FixedAsset.InvalidAccount", result.FirstError.Code);
    }

    /// <summary>Spec §36 Asset Categories/Classes -- unlike Cost Center (only ever assigned after the
    /// fact via Transfer), set at registration since a category is intrinsic to what the asset is.</summary>
    [Fact]
    public async Task Handle_CategoryAndMatchingClass_BothAreCarried()
    {
        var category = AssetCategory.Create("IT", "IT Equipment");
        _fixture.DbContext.AssetCategories.Add(category);
        var assetClass = AssetClass.Create("LAPTOP", "Laptops", category.Id);
        _fixture.DbContext.AssetClasses.Add(assetClass);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(
            new CreateFixedAssetCommand(
                "FA10", "Laptop #1", null, _assetAccountId, _accumulatedDepreciationAccountId, _depreciationExpenseAccountId,
                new DateOnly(2026, 1, 1), 2000m, 200m, 24, new DateOnly(2026, 1, 1),
                AssetCategoryId: category.Id, AssetClassId: assetClass.Id),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        var asset = await _fixture.DbContext.FixedAssets.FirstAsync(a => a.Id == result.Value);
        Assert.Equal(category.Id, asset.AssetCategoryId);
        Assert.Equal(assetClass.Id, asset.AssetClassId);
    }

    [Fact]
    public async Task Handle_ClassOnly_ImpliesItsOwnCategory()
    {
        var category = AssetCategory.Create("IT", "IT Equipment");
        _fixture.DbContext.AssetCategories.Add(category);
        var assetClass = AssetClass.Create("LAPTOP", "Laptops", category.Id);
        _fixture.DbContext.AssetClasses.Add(assetClass);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(
            new CreateFixedAssetCommand(
                "FA11", "Laptop #2", null, _assetAccountId, _accumulatedDepreciationAccountId, _depreciationExpenseAccountId,
                new DateOnly(2026, 1, 1), 2000m, 200m, 24, new DateOnly(2026, 1, 1),
                AssetClassId: assetClass.Id),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        var asset = await _fixture.DbContext.FixedAssets.FirstAsync(a => a.Id == result.Value);
        Assert.Equal(category.Id, asset.AssetCategoryId);
    }

    [Fact]
    public async Task Handle_ClassFromADifferentCategoryThanSpecified_FailsValidation()
    {
        var itCategory = AssetCategory.Create("IT", "IT Equipment");
        var vehicleCategory = AssetCategory.Create("VEHICLES", "Vehicles");
        _fixture.DbContext.AssetCategories.AddRange(itCategory, vehicleCategory);
        var truckClass = AssetClass.Create("TRUCK", "Trucks", vehicleCategory.Id);
        _fixture.DbContext.AssetClasses.Add(truckClass);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(
            new CreateFixedAssetCommand(
                "FA12", "Mismatched", null, _assetAccountId, _accumulatedDepreciationAccountId, _depreciationExpenseAccountId,
                new DateOnly(2026, 1, 1), 2000m, 200m, 24, new DateOnly(2026, 1, 1),
                AssetCategoryId: itCategory.Id, AssetClassId: truckClass.Id),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FixedAsset.CategoryClassMismatch", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
