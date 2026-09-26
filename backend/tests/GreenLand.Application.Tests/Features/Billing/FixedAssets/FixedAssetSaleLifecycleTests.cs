using GreenLand.Application.Features.Billing.FixedAssets.Commands.CreateFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.RunDepreciation;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.SellFixedAsset;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.FixedAssets;

/// <summary>Proves the Asset Sale gain/loss plug for real -- proceeds above net book value post a
/// credit (gain), proceeds below post a debit (loss), and proceeds exactly equal to net book value
/// omit the gain/loss line entirely -- while every journal entry still balances Dr = Cr, the same
/// "prove the arithmetic for real" bar the sibling Dispose (Write-Off) lifecycle test already set.
/// </summary>
public class FixedAssetSaleLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _assetAccountId;
    private readonly Guid _accumulatedDepreciationAccountId;
    private readonly Guid _depreciationExpenseAccountId;
    private readonly Guid _cashAccountId;
    private readonly Guid _gainOrLossAccountId;

    public FixedAssetSaleLifecycleTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var assetAccount = Account.Create("1500", "Equipment", AccountType.Asset, isPostingAccount: true);
        var accumulatedDepreciationAccount = Account.Create("1590", "Accumulated Depreciation - Equipment", AccountType.Asset, isPostingAccount: true);
        var depreciationExpenseAccount = Account.Create("6100", "Depreciation Expense", AccountType.Expense, isPostingAccount: true);
        var cashAccount = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var gainOrLossAccount = Account.Create("6910", "Gain/Loss on Disposal of Assets", AccountType.Expense, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(assetAccount, accumulatedDepreciationAccount, depreciationExpenseAccount, cashAccount, gainOrLossAccount);
        _fixture.DbContext.SaveChanges();

        _fiscalPeriodId = january.Id;
        _assetAccountId = assetAccount.Id;
        _accumulatedDepreciationAccountId = accumulatedDepreciationAccount.Id;
        _depreciationExpenseAccountId = depreciationExpenseAccount.Id;
        _cashAccountId = cashAccount.Id;
        _gainOrLossAccountId = gainOrLossAccount.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateFixedAssetCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private RunDepreciationCommandHandler DepreciationHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private SellFixedAssetCommandHandler SellHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    private async Task<Guid> CreateAndDepreciateOnceAsync()
    {
        // Cost 12000, no residual, 12-month life -> 1000/month. One run leaves NBV = 11000.
        var createResult = await CreateHandler().Handle(
            new CreateFixedAssetCommand(
                "FA1", "Delivery Van", null, _assetAccountId, _accumulatedDepreciationAccountId, _depreciationExpenseAccountId,
                new DateOnly(2026, 1, 1), 12000m, 0m, 12, new DateOnly(2026, 1, 1)),
            CancellationToken.None);
        Assert.True(createResult.IsSuccess);
        var assetId = createResult.Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var runResult = await DepreciationHandler().Handle(new RunDepreciationCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 31)), CancellationToken.None);
        Assert.True(runResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return assetId;
    }

    [Fact]
    public async Task Sell_ProceedsAboveNetBookValue_PostsGainAsCredit()
    {
        var assetId = await CreateAndDepreciateOnceAsync(); // NBV = 11000

        var result = await SellHandler().Handle(
            new SellFixedAssetCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 2, 1), 13000m, _cashAccountId, _gainOrLossAccountId, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.SourceType == "FixedAssetSale");
        Assert.Equal(13000m, entry.Lines.Single(l => l.AccountId == _cashAccountId).DebitAmount);
        Assert.Equal(1000m, entry.Lines.Single(l => l.AccountId == _accumulatedDepreciationAccountId).DebitAmount);
        Assert.Equal(2000m, entry.Lines.Single(l => l.AccountId == _gainOrLossAccountId).CreditAmount); // 13000 - 11000 = 2000 gain
        Assert.Equal(12000m, entry.Lines.Single(l => l.AccountId == _assetAccountId).CreditAmount);
        Assert.Equal(entry.Lines.Sum(l => l.DebitAmount), entry.Lines.Sum(l => l.CreditAmount));

        var soldAsset = await _fixture.DbContext.FixedAssets.FirstAsync(a => a.Id == assetId);
        Assert.Equal(FixedAssetStatus.Disposed, soldAsset.Status);
    }

    [Fact]
    public async Task Sell_ProceedsBelowNetBookValue_PostsLossAsDebit()
    {
        var assetId = await CreateAndDepreciateOnceAsync(); // NBV = 11000

        var result = await SellHandler().Handle(
            new SellFixedAssetCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 2, 1), 9000m, _cashAccountId, _gainOrLossAccountId, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.SourceType == "FixedAssetSale");
        Assert.Equal(9000m, entry.Lines.Single(l => l.AccountId == _cashAccountId).DebitAmount);
        Assert.Equal(1000m, entry.Lines.Single(l => l.AccountId == _accumulatedDepreciationAccountId).DebitAmount);
        Assert.Equal(2000m, entry.Lines.Single(l => l.AccountId == _gainOrLossAccountId).DebitAmount); // 11000 - 9000 = 2000 loss
        Assert.Equal(12000m, entry.Lines.Single(l => l.AccountId == _assetAccountId).CreditAmount);
        Assert.Equal(entry.Lines.Sum(l => l.DebitAmount), entry.Lines.Sum(l => l.CreditAmount));
    }

    [Fact]
    public async Task Sell_ProceedsEqualNetBookValue_OmitsGainOrLossLine()
    {
        var assetId = await CreateAndDepreciateOnceAsync(); // NBV = 11000

        var result = await SellHandler().Handle(
            new SellFixedAssetCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 2, 1), 11000m, _cashAccountId, _gainOrLossAccountId, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.SourceType == "FixedAssetSale");
        Assert.DoesNotContain(entry.Lines, l => l.AccountId == _gainOrLossAccountId);
        Assert.Equal(3, entry.Lines.Count); // cash, accumulated depreciation, asset cost -- no gain/loss line
        Assert.Equal(entry.Lines.Sum(l => l.DebitAmount), entry.Lines.Sum(l => l.CreditAmount));
    }

    [Fact]
    public async Task Sell_AlreadyDisposedAsset_ReturnsNotActive()
    {
        var assetId = await CreateAndDepreciateOnceAsync();
        var first = await SellHandler().Handle(
            new SellFixedAssetCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 2, 1), 11000m, _cashAccountId, _gainOrLossAccountId, null),
            CancellationToken.None);
        Assert.True(first.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await SellHandler().Handle(
            new SellFixedAssetCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 2, 2), 500m, _cashAccountId, _gainOrLossAccountId, null),
            CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("FixedAsset.NotActive", second.FirstError.Code);
    }

    [Fact]
    public async Task Sell_InactiveProceedsAccount_ReturnsValidationError()
    {
        var assetId = await CreateAndDepreciateOnceAsync();
        var inactiveAccount = Account.Create("1020", "Retired Bank", AccountType.Asset, isPostingAccount: true);
        inactiveAccount.Deactivate();
        _fixture.DbContext.Accounts.Add(inactiveAccount);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await SellHandler().Handle(
            new SellFixedAssetCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 2, 1), 11000m, inactiveAccount.Id, _gainOrLossAccountId, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FixedAsset.InvalidProceedsAccount", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
