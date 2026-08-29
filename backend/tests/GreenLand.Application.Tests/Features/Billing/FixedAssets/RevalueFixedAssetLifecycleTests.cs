using GreenLand.Application.Features.Billing.FixedAssets.Commands.CreateFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.DisposeFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.RevalueFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.RunDepreciation;
using GreenLand.Application.Features.Billing.FixedAssets.Queries.ListFixedAssets;
using GreenLand.Application.Features.Billing.FixedAssets.Queries.ListRevaluationEntries;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.FixedAssets;

/// <summary>Proves a revaluation adjusts the asset's own carrying value for real, and that this
/// needs no coordinated change anywhere else -- <c>RunDepreciation</c>'s clamp and
/// <c>DisposeFixedAssetCommandHandler</c>'s write-off amount both read <c>AcquisitionCost</c> live,
/// so a revaluation posted between two other events is picked up automatically.</summary>
public class RevalueFixedAssetLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _assetAccountId;
    private readonly Guid _accumulatedDepreciationAccountId;
    private readonly Guid _depreciationExpenseAccountId;
    private readonly Guid _revaluationAccountId;
    private readonly Guid _lossAccountId;

    public RevalueFixedAssetLifecycleTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        var assetAccount = Account.Create("1500", "Equipment", AccountType.Asset, isPostingAccount: true);
        var accumulatedDepreciationAccount = Account.Create("1590", "Accumulated Depreciation - Equipment", AccountType.Asset, isPostingAccount: true);
        var depreciationExpenseAccount = Account.Create("6100", "Depreciation Expense", AccountType.Expense, isPostingAccount: true);
        var revaluationAccount = Account.Create("3900", "Revaluation Adjustment", AccountType.Equity, isPostingAccount: true);
        var lossAccount = Account.Create("6900", "Loss on Disposal of Assets", AccountType.Expense, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(assetAccount, accumulatedDepreciationAccount, depreciationExpenseAccount, revaluationAccount, lossAccount);
        _fixture.DbContext.SaveChanges();

        _fiscalPeriodId = january.Id;
        _assetAccountId = assetAccount.Id;
        _accumulatedDepreciationAccountId = accumulatedDepreciationAccount.Id;
        _depreciationExpenseAccountId = depreciationExpenseAccount.Id;
        _revaluationAccountId = revaluationAccount.Id;
        _lossAccountId = lossAccount.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateFixedAssetCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private RevalueFixedAssetCommandHandler RevalueHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private RunDepreciationCommandHandler DepreciationHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private DisposeFixedAssetCommandHandler DisposeHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private ListFixedAssetsQueryHandler ListHandler() => new(_fixture.DbContext);
    private ListRevaluationEntriesQueryHandler ListRevaluationsHandler() => new(_fixture.DbContext);

    private async Task<Guid> CreateAssetAsync(decimal cost = 12000m, decimal residual = 0m, int usefulLifeMonths = 12)
    {
        var result = await CreateHandler().Handle(
            new CreateFixedAssetCommand(
                "FA1", "Delivery Van", null, _assetAccountId, _accumulatedDepreciationAccountId, _depreciationExpenseAccountId,
                new DateOnly(2026, 1, 1), cost, residual, usefulLifeMonths, new DateOnly(2026, 1, 1)),
            CancellationToken.None);
        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    [Fact]
    public async Task Revalue_PositiveAdjustment_PostsDrAssetCrRevaluationAndIncreasesAcquisitionCost()
    {
        var assetId = await CreateAssetAsync(cost: 12000m);

        var result = await RevalueHandler().Handle(
            new RevalueFixedAssetCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 20), 3000m, _revaluationAccountId, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.SourceType == "AssetRevaluation");
        Assert.Equal(entry.Id, result.Value); // the command must return the actual posted journal entry's id
        Assert.Equal(3000m, entry.Lines.Single(l => l.AccountId == _assetAccountId).DebitAmount);
        Assert.Equal(3000m, entry.Lines.Single(l => l.AccountId == _revaluationAccountId).CreditAmount);
        Assert.Equal(entry.Lines.Sum(l => l.DebitAmount), entry.Lines.Sum(l => l.CreditAmount));

        var asset = (await ListHandler().Handle(new ListFixedAssetsQuery(), CancellationToken.None)).Value.Single(a => a.Id == assetId);
        Assert.Equal(15000m, asset.AcquisitionCost);
        Assert.Equal(1250m, asset.MonthlyDepreciationAmount); // 15000 / 12, picked up automatically

        var revaluations = (await ListRevaluationsHandler().Handle(new ListRevaluationEntriesQuery(assetId), CancellationToken.None)).Value;
        Assert.Single(revaluations);
        Assert.Equal(3000m, revaluations[0].Amount);
    }

    [Fact]
    public async Task Revalue_NegativeAdjustment_PostsDrRevaluationCrAssetAndDecreasesAcquisitionCost()
    {
        var assetId = await CreateAssetAsync(cost: 12000m);

        var result = await RevalueHandler().Handle(
            new RevalueFixedAssetCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 20), -2000m, _revaluationAccountId, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.SourceType == "AssetRevaluation");
        Assert.Equal(2000m, entry.Lines.Single(l => l.AccountId == _revaluationAccountId).DebitAmount);
        Assert.Equal(2000m, entry.Lines.Single(l => l.AccountId == _assetAccountId).CreditAmount);

        var asset = (await ListHandler().Handle(new ListFixedAssetsQuery(), CancellationToken.None)).Value.Single(a => a.Id == assetId);
        Assert.Equal(10000m, asset.AcquisitionCost);
    }

    [Fact]
    public async Task RunDepreciation_AfterRevaluation_MonthlyAmountAndClampBothReflectTheNewCostAutomatically()
    {
        // Cost 12000, no residual, 12-month life -> 1000/month normally.
        var assetId = await CreateAssetAsync();

        // Revalue down by 300 (new cost 11700) -- proving RunDepreciationCommandHandler needed zero
        // changes to honor the revalued cost, since it already reads asset.AcquisitionCost live.
        var revalueResult = await RevalueHandler().Handle(
            new RevalueFixedAssetCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 5), -300m, _revaluationAccountId, null),
            CancellationToken.None);
        Assert.True(revalueResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var assetAfterRevalue = (await ListHandler().Handle(new ListFixedAssetsQuery(), CancellationToken.None)).Value.Single(a => a.Id == assetId);
        Assert.Equal(975m, assetAfterRevalue.MonthlyDepreciationAmount); // 11700 / 12, not the original 1000

        var runResult = await DepreciationHandler().Handle(new RunDepreciationCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 31)), CancellationToken.None);
        Assert.True(runResult.IsSuccess);

        var depreciationEntry = await _fixture.DbContext.DepreciationEntries.SingleAsync(e => e.FixedAssetId == assetId);
        Assert.Equal(975m, depreciationEntry.Amount); // the new monthly amount, not the original 1000

        var asset = (await ListHandler().Handle(new ListFixedAssetsQuery(), CancellationToken.None)).Value.Single(a => a.Id == assetId);
        Assert.Equal(10725m, asset.NetBookValue); // 11700 - 975
    }

    [Fact]
    public async Task Dispose_AfterRevaluation_WritesOffTheRevaluedCost()
    {
        var assetId = await CreateAssetAsync(cost: 12000m);

        await RevalueHandler().Handle(
            new RevalueFixedAssetCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 5), 3000m, _revaluationAccountId, null),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var disposeResult = await DisposeHandler().Handle(
            new DisposeFixedAssetCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 10), _lossAccountId, null), CancellationToken.None);
        Assert.True(disposeResult.IsSuccess);

        var disposalEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.SourceType == "FixedAssetDisposal");
        // Cr Equipment for the revalued 15000, not the original 12000 -- proving Dispose picked up the new cost with no code change.
        Assert.Equal(15000m, disposalEntry.Lines.Single(l => l.AccountId == _assetAccountId).CreditAmount);
        Assert.Equal(15000m, disposalEntry.Lines.Single(l => l.AccountId == _lossAccountId).DebitAmount);
    }

    [Fact]
    public async Task Revalue_WouldDropAtOrBelowResidualValue_ReturnsValidationError()
    {
        var assetId = await CreateAssetAsync(cost: 12000m, residual: 2000m);

        var result = await RevalueHandler().Handle(
            new RevalueFixedAssetCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 20), -10000m, _revaluationAccountId, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FixedAsset.Invalid", result.FirstError.Code);
    }

    [Fact]
    public async Task Revalue_DisposedAsset_ReturnsInvalidTransition()
    {
        var assetId = await CreateAssetAsync();
        var asset = await _fixture.DbContext.FixedAssets.FindAsync(assetId);
        asset!.MarkDisposed();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await RevalueHandler().Handle(
            new RevalueFixedAssetCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 20), 1000m, _revaluationAccountId, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FixedAsset.InvalidTransition", result.FirstError.Code);
    }

    [Fact]
    public async Task Revalue_InactiveRevaluationAccount_ReturnsValidationError()
    {
        var assetId = await CreateAssetAsync();
        var inactiveAccount = Account.Create("3901", "Retired Revaluation Account", AccountType.Equity, isPostingAccount: true);
        inactiveAccount.Deactivate();
        _fixture.DbContext.Accounts.Add(inactiveAccount);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await RevalueHandler().Handle(
            new RevalueFixedAssetCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 20), 1000m, inactiveAccount.Id, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FixedAsset.InvalidRevaluationAccount", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
