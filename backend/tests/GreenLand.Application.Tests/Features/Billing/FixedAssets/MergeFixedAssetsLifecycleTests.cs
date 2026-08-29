using GreenLand.Application.Features.Billing.FixedAssets.Commands.CreateFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.MergeFixedAssets;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.RecordAssetImpairment;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.RevalueFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.RunDepreciation;
using GreenLand.Application.Features.Billing.FixedAssets.Queries.ListFixedAssets;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.FixedAssets;

/// <summary>Proves a merge preserves the sources' total booked value in the one new asset it creates
/// with zero Journal Entry (every source shares the same GL accounts, so the total balance in them
/// is unaffected -- only the subledger consolidation changes), the mirror image of Split's own
/// no-history precondition and reasoning.</summary>
public class MergeFixedAssetsLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _assetAccountId;
    private readonly Guid _accumulatedDepreciationAccountId;
    private readonly Guid _depreciationExpenseAccountId;
    private readonly Guid _otherAssetAccountId;
    private readonly Guid _impairmentLossAccountId;

    public MergeFixedAssetsLifecycleTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        var assetAccount = Account.Create("1500", "Equipment", AccountType.Asset, isPostingAccount: true);
        var accumulatedDepreciationAccount = Account.Create("1590", "Accumulated Depreciation - Equipment", AccountType.Asset, isPostingAccount: true);
        var depreciationExpenseAccount = Account.Create("6100", "Depreciation Expense", AccountType.Expense, isPostingAccount: true);
        var otherAssetAccount = Account.Create("1510", "Vehicles", AccountType.Asset, isPostingAccount: true);
        var impairmentLossAccount = Account.Create("6920", "Impairment Loss", AccountType.Expense, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(assetAccount, accumulatedDepreciationAccount, depreciationExpenseAccount, otherAssetAccount, impairmentLossAccount);
        _fixture.DbContext.SaveChanges();

        _fiscalPeriodId = january.Id;
        _assetAccountId = assetAccount.Id;
        _accumulatedDepreciationAccountId = accumulatedDepreciationAccount.Id;
        _depreciationExpenseAccountId = depreciationExpenseAccount.Id;
        _otherAssetAccountId = otherAssetAccount.Id;
        _impairmentLossAccountId = impairmentLossAccount.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateFixedAssetCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private MergeFixedAssetsCommandHandler MergeHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);
    private RunDepreciationCommandHandler DepreciationHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private RecordAssetImpairmentCommandHandler ImpairmentHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private RevalueFixedAssetCommandHandler RevalueHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private ListFixedAssetsQueryHandler ListHandler() => new(_fixture.DbContext);

    private async Task<Guid> CreateAssetAsync(string code, decimal cost, Guid? assetAccountId = null)
    {
        var result = await CreateHandler().Handle(
            new CreateFixedAssetCommand(
                code, $"Asset {code}", null, assetAccountId ?? _assetAccountId, _accumulatedDepreciationAccountId, _depreciationExpenseAccountId,
                new DateOnly(2026, 1, 1), cost, 0m, 12, new DateOnly(2026, 1, 1)),
            CancellationToken.None);
        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    [Fact]
    public async Task Merge_TwoValidSources_CreatesMergedAssetAndDisposesSources()
    {
        var idA = await CreateAssetAsync("FA-A", 7000m);
        var idB = await CreateAssetAsync("FA-B", 5000m);

        var result = await MergeHandler().Handle(
            new MergeFixedAssetsCommand([idA, idB], "FA-MERGED", "Merged Asset", null, new DateOnly(2026, 1, 1), 0m, 12, new DateOnly(2026, 1, 1)),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var assets = (await ListHandler().Handle(new ListFixedAssetsQuery(), CancellationToken.None)).Value;

        var sourceA = assets.Single(a => a.Id == idA);
        var sourceB = assets.Single(a => a.Id == idB);
        Assert.Equal("Disposed", sourceA.Status);
        Assert.Equal("Disposed", sourceB.Status);
        Assert.Equal(result.Value, sourceA.MergedIntoFixedAssetId);
        Assert.Equal(result.Value, sourceB.MergedIntoFixedAssetId);

        var merged = assets.Single(a => a.Id == result.Value);
        Assert.Equal("Active", merged.Status);
        // Total booked value preserved exactly -- nothing lost or gained.
        Assert.Equal(12000m, merged.AcquisitionCost);
        Assert.Equal(_assetAccountId, merged.AssetAccountId);
        Assert.Equal(_accumulatedDepreciationAccountId, merged.AccumulatedDepreciationAccountId);
        Assert.Equal(_depreciationExpenseAccountId, merged.DepreciationExpenseAccountId);
    }

    [Fact]
    public async Task Merge_NoJournalEntryPosted()
    {
        var idA = await CreateAssetAsync("FA-A", 7000m);
        var idB = await CreateAssetAsync("FA-B", 5000m);

        var result = await MergeHandler().Handle(
            new MergeFixedAssetsCommand([idA, idB], "FA-MERGED", "Merged Asset", null, new DateOnly(2026, 1, 1), 0m, 12, new DateOnly(2026, 1, 1)),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(_fixture.DbContext.JournalEntries);
    }

    [Fact]
    public async Task Merge_ThreeSources_SumsAllThreeCosts()
    {
        var idA = await CreateAssetAsync("FA-A", 3000m);
        var idB = await CreateAssetAsync("FA-B", 4000m);
        var idC = await CreateAssetAsync("FA-C", 5000m);

        var result = await MergeHandler().Handle(
            new MergeFixedAssetsCommand([idA, idB, idC], "FA-MERGED", "Merged Asset", null, new DateOnly(2026, 1, 1), 0m, 12, new DateOnly(2026, 1, 1)),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var merged = (await ListHandler().Handle(new ListFixedAssetsQuery(), CancellationToken.None)).Value.Single(a => a.Id == result.Value);
        Assert.Equal(12000m, merged.AcquisitionCost);
    }

    [Fact]
    public async Task Merge_MismatchedAssetAccounts_ReturnsAccountMismatchError()
    {
        var idA = await CreateAssetAsync("FA-A", 7000m);
        var idB = await CreateAssetAsync("FA-B", 5000m, assetAccountId: _otherAssetAccountId);

        var result = await MergeHandler().Handle(
            new MergeFixedAssetsCommand([idA, idB], "FA-MERGED", "Merged Asset", null, new DateOnly(2026, 1, 1), 0m, 12, new DateOnly(2026, 1, 1)),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FixedAsset.MergeAccountMismatch", result.FirstError.Code);
    }

    [Fact]
    public async Task Merge_SourceAlreadyHasDepreciationHistory_ReturnsHasHistoryError()
    {
        var idA = await CreateAssetAsync("FA-A", 7000m);
        var idB = await CreateAssetAsync("FA-B", 5000m);
        var runResult = await DepreciationHandler().Handle(new RunDepreciationCommand(idA, _fiscalPeriodId, new DateOnly(2026, 1, 31)), CancellationToken.None);
        Assert.True(runResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await MergeHandler().Handle(
            new MergeFixedAssetsCommand([idA, idB], "FA-MERGED", "Merged Asset", null, new DateOnly(2026, 1, 1), 0m, 12, new DateOnly(2026, 1, 1)),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FixedAsset.HasHistory", result.FirstError.Code);
    }

    [Fact]
    public async Task Merge_SourceAlreadyHasImpairmentHistory_ReturnsHasHistoryError()
    {
        var idA = await CreateAssetAsync("FA-A", 7000m);
        var idB = await CreateAssetAsync("FA-B", 5000m);
        var impairResult = await ImpairmentHandler().Handle(
            new RecordAssetImpairmentCommand(idB, _fiscalPeriodId, new DateOnly(2026, 1, 10), 1000m, _impairmentLossAccountId, null),
            CancellationToken.None);
        Assert.True(impairResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await MergeHandler().Handle(
            new MergeFixedAssetsCommand([idA, idB], "FA-MERGED", "Merged Asset", null, new DateOnly(2026, 1, 1), 0m, 12, new DateOnly(2026, 1, 1)),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FixedAsset.HasHistory", result.FirstError.Code);
    }

    [Fact]
    public async Task Merge_OneSourceAlreadyDisposed_ReturnsNotActiveError()
    {
        var idA = await CreateAssetAsync("FA-A", 7000m);
        var idB = await CreateAssetAsync("FA-B", 5000m);
        var assetB = await _fixture.DbContext.FixedAssets.FindAsync(idB);
        assetB!.MarkDisposed();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await MergeHandler().Handle(
            new MergeFixedAssetsCommand([idA, idB], "FA-MERGED", "Merged Asset", null, new DateOnly(2026, 1, 1), 0m, 12, new DateOnly(2026, 1, 1)),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FixedAsset.NotActive", result.FirstError.Code);
    }

    [Fact]
    public async Task Merge_DuplicateSourceId_ReturnsNotFoundError()
    {
        // The same id counted twice in the request never resolves to two distinct rows from the DB
        // query, so sources.Count falls short of sourceIds.Count -- a safe failure even without the
        // validator's own "must be distinct" rule in front of it.
        var idA = await CreateAssetAsync("FA-A", 7000m);

        var result = await MergeHandler().Handle(
            new MergeFixedAssetsCommand([idA, idA], "FA-MERGED", "Merged Asset", null, new DateOnly(2026, 1, 1), 0m, 12, new DateOnly(2026, 1, 1)),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FixedAsset.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Merge_MergedCodeAlreadyTaken_ReturnsCodeTakenError()
    {
        var idA = await CreateAssetAsync("FA-A", 7000m);
        var idB = await CreateAssetAsync("FA-B", 5000m);

        var result = await MergeHandler().Handle(
            new MergeFixedAssetsCommand([idA, idB], "FA-A", "Merged Asset", null, new DateOnly(2026, 1, 1), 0m, 12, new DateOnly(2026, 1, 1)),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FixedAsset.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
