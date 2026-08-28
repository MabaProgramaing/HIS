using GreenLand.Application.Features.Billing.FixedAssets.Commands.CreateFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.DisposeFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.RecordAssetImpairment;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.RunDepreciation;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.SellFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Queries.ListAssetImpairments;
using GreenLand.Application.Features.Billing.FixedAssets.Queries.ListFixedAssets;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.FixedAssets;

/// <summary>Proves an impairment write-down reduces net book value for real, that it shares the
/// asset's own Accumulated Depreciation account with regular depreciation (so both Dispose and Sell
/// clear the combined balance correctly), and that it feeds back into RunDepreciation's own
/// remaining-depreciable clamp so depreciation can't keep charging past a book value impairment
/// already reduced.</summary>
public class AssetImpairmentLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _assetAccountId;
    private readonly Guid _accumulatedDepreciationAccountId;
    private readonly Guid _depreciationExpenseAccountId;
    private readonly Guid _impairmentLossAccountId;
    private readonly Guid _cashAccountId;
    private readonly Guid _gainOrLossAccountId;

    public AssetImpairmentLifecycleTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var assetAccount = Account.Create("1500", "Equipment", AccountType.Asset, isPostingAccount: true);
        var accumulatedDepreciationAccount = Account.Create("1590", "Accumulated Depreciation - Equipment", AccountType.Asset, isPostingAccount: true);
        var depreciationExpenseAccount = Account.Create("6100", "Depreciation Expense", AccountType.Expense, isPostingAccount: true);
        var impairmentLossAccount = Account.Create("6920", "Impairment Loss", AccountType.Expense, isPostingAccount: true);
        var cashAccount = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var gainOrLossAccount = Account.Create("6910", "Gain/Loss on Disposal of Assets", AccountType.Expense, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(assetAccount, accumulatedDepreciationAccount, depreciationExpenseAccount, impairmentLossAccount, cashAccount, gainOrLossAccount);
        _fixture.DbContext.SaveChanges();

        _fiscalPeriodId = january.Id;
        _assetAccountId = assetAccount.Id;
        _accumulatedDepreciationAccountId = accumulatedDepreciationAccount.Id;
        _depreciationExpenseAccountId = depreciationExpenseAccount.Id;
        _impairmentLossAccountId = impairmentLossAccount.Id;
        _cashAccountId = cashAccount.Id;
        _gainOrLossAccountId = gainOrLossAccount.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateFixedAssetCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private RunDepreciationCommandHandler DepreciationHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private RecordAssetImpairmentCommandHandler ImpairmentHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private DisposeFixedAssetCommandHandler DisposeHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private SellFixedAssetCommandHandler SellHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private ListFixedAssetsQueryHandler ListHandler() => new(_fixture.DbContext);
    private ListAssetImpairmentsQueryHandler ListImpairmentsHandler() => new(_fixture.DbContext);

    private async Task<Guid> CreateAssetAsync(decimal cost = 12000m, decimal residual = 0m, int usefulLifeMonths = 12)
    {
        var createResult = await CreateHandler().Handle(
            new CreateFixedAssetCommand(
                "FA1", "Delivery Van", null, _assetAccountId, _accumulatedDepreciationAccountId, _depreciationExpenseAccountId,
                new DateOnly(2026, 1, 1), cost, residual, usefulLifeMonths, new DateOnly(2026, 1, 1)),
            CancellationToken.None);
        Assert.True(createResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        return createResult.Value;
    }

    [Fact]
    public async Task RecordImpairment_ReducesNetBookValueAndPostsCorrectJournalEntry()
    {
        var assetId = await CreateAssetAsync(); // NBV = 12000, no depreciation yet

        var result = await ImpairmentHandler().Handle(
            new RecordAssetImpairmentCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 20), 3000m, _impairmentLossAccountId, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.SourceType == "AssetImpairment");
        Assert.Equal(entry.Id, result.Value); // the command must return the actual posted journal entry's id, not the ledger row's own id
        Assert.Equal(3000m, entry.Lines.Single(l => l.AccountId == _impairmentLossAccountId).DebitAmount);
        Assert.Equal(3000m, entry.Lines.Single(l => l.AccountId == _accumulatedDepreciationAccountId).CreditAmount);
        Assert.Equal(entry.Lines.Sum(l => l.DebitAmount), entry.Lines.Sum(l => l.CreditAmount));

        var asset = (await ListHandler().Handle(new ListFixedAssetsQuery(), CancellationToken.None)).Value.Single(a => a.Id == assetId);
        Assert.Equal(3000m, asset.AccumulatedImpairment);
        Assert.Equal(9000m, asset.NetBookValue); // 12000 - 3000

        var impairments = (await ListImpairmentsHandler().Handle(new ListAssetImpairmentsQuery(assetId), CancellationToken.None)).Value;
        Assert.Single(impairments);
        Assert.Equal(3000m, impairments[0].Amount);
    }

    [Fact]
    public async Task RecordImpairment_AmountExceedsNetBookValue_ReturnsValidationError()
    {
        var assetId = await CreateAssetAsync(cost: 5000m); // NBV = 5000

        var result = await ImpairmentHandler().Handle(
            new RecordAssetImpairmentCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 20), 6000m, _impairmentLossAccountId, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("AssetImpairment.ExceedsNetBookValue", result.FirstError.Code);
    }

    [Fact]
    public async Task RunDepreciation_AfterImpairment_ClampsToTheReducedRemainingBook()
    {
        // Cost 12000, no residual, 12-month life -> 1000/month normally.
        var assetId = await CreateAssetAsync();

        // Impair 11500 immediately -- only 500 of book value left, less than one month's depreciation.
        var impairResult = await ImpairmentHandler().Handle(
            new RecordAssetImpairmentCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 5), 11500m, _impairmentLossAccountId, null),
            CancellationToken.None);
        Assert.True(impairResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // The next depreciation run must clamp to the remaining 500, not the usual 1000/month.
        var runResult = await DepreciationHandler().Handle(new RunDepreciationCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 31)), CancellationToken.None);
        Assert.True(runResult.IsSuccess);

        var depreciationEntry = await _fixture.DbContext.DepreciationEntries.SingleAsync(e => e.FixedAssetId == assetId);
        Assert.Equal(500m, depreciationEntry.Amount);

        var asset = (await ListHandler().Handle(new ListFixedAssetsQuery(), CancellationToken.None)).Value.Single(a => a.Id == assetId);
        Assert.Equal(0m, asset.NetBookValue); // fully consumed: 12000 - 11500 impairment - 500 depreciation

        // Fully depreciated (combined with impairment) -- no further run allowed.
        var overRun = await DepreciationHandler().Handle(new RunDepreciationCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 2, 28)), CancellationToken.None);
        Assert.True(overRun.IsFailure);
        Assert.Equal("Depreciation.FullyDepreciated", overRun.FirstError.Code);
    }

    [Fact]
    public async Task Dispose_AfterImpairment_ClearsCombinedAccumulatedContraAccount()
    {
        var assetId = await CreateAssetAsync(); // cost 12000
        await ImpairmentHandler().Handle(new RecordAssetImpairmentCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 5), 4000m, _impairmentLossAccountId, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        await DepreciationHandler().Handle(new RunDepreciationCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 31)), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        // NBV before dispose: 12000 - 4000 impairment - 1000 depreciation = 7000.

        var disposeResult = await DisposeHandler().Handle(
            new DisposeFixedAssetCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 2, 1), _impairmentLossAccountId, null), CancellationToken.None);
        Assert.True(disposeResult.IsSuccess);

        var disposalEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.SourceType == "FixedAssetDisposal");
        // Dr Accumulated Depreciation for the combined 5000 (4000 impairment + 1000 depreciation).
        Assert.Equal(5000m, disposalEntry.Lines.Single(l => l.AccountId == _accumulatedDepreciationAccountId).DebitAmount);
        // Dr Loss on Disposal for the remaining 7000 net book value (reusing the same account passed
        // as LossOnDisposalAccountId here; only one line in this entry targets it).
        Assert.Equal(7000m, disposalEntry.Lines.Single(l => l.AccountId == _impairmentLossAccountId).DebitAmount);
        Assert.Equal(12000m, disposalEntry.Lines.Single(l => l.AccountId == _assetAccountId).CreditAmount);
        Assert.Equal(disposalEntry.Lines.Sum(l => l.DebitAmount), disposalEntry.Lines.Sum(l => l.CreditAmount));
    }

    [Fact]
    public async Task Sell_AfterImpairment_ComputesGainOrLossAgainstReducedNetBookValue()
    {
        var assetId = await CreateAssetAsync(); // cost 12000
        await ImpairmentHandler().Handle(new RecordAssetImpairmentCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 5), 4000m, _impairmentLossAccountId, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        // NBV = 12000 - 4000 = 8000.

        var sellResult = await SellHandler().Handle(
            new SellFixedAssetCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 2, 1), 9000m, _cashAccountId, _gainOrLossAccountId, null),
            CancellationToken.None);
        Assert.True(sellResult.IsSuccess);

        var saleEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.SourceType == "FixedAssetSale");
        Assert.Equal(9000m, saleEntry.Lines.Single(l => l.AccountId == _cashAccountId).DebitAmount);
        Assert.Equal(4000m, saleEntry.Lines.Single(l => l.AccountId == _accumulatedDepreciationAccountId).DebitAmount);
        Assert.Equal(1000m, saleEntry.Lines.Single(l => l.AccountId == _gainOrLossAccountId).CreditAmount); // 9000 - 8000 = 1000 gain
        Assert.Equal(12000m, saleEntry.Lines.Single(l => l.AccountId == _assetAccountId).CreditAmount);
        Assert.Equal(saleEntry.Lines.Sum(l => l.DebitAmount), saleEntry.Lines.Sum(l => l.CreditAmount));
    }

    [Fact]
    public async Task RecordImpairment_InactiveAsset_ReturnsNotActive()
    {
        var assetId = await CreateAssetAsync();
        var disposeResult = await DisposeHandler().Handle(
            new DisposeFixedAssetCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 10), _impairmentLossAccountId, null), CancellationToken.None);
        Assert.True(disposeResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ImpairmentHandler().Handle(
            new RecordAssetImpairmentCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 20), 100m, _impairmentLossAccountId, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FixedAsset.NotActive", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
