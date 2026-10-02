using GreenLand.Application.Features.Billing.FixedAssets.Commands.CreateFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.DisposeFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.RunDepreciation;
using GreenLand.Application.Features.Billing.Reports.Queries.GetFixedAssetReconciliation;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.Reports;

public class GetFixedAssetReconciliationQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _assetAccountId;
    private readonly Guid _accumulatedDepreciationAccountId;
    private readonly Guid _depreciationExpenseAccountId;
    private readonly Guid _lossOnDisposalAccountId;

    public GetFixedAssetReconciliationQueryHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var assetAccount = Account.Create("1500", "Equipment", AccountType.Asset, isPostingAccount: true);
        var accumulatedDepreciationAccount = Account.Create("1590", "Accumulated Depreciation", AccountType.Asset, isPostingAccount: true);
        var depreciationExpenseAccount = Account.Create("6100", "Depreciation Expense", AccountType.Expense, isPostingAccount: true);
        var lossOnDisposalAccount = Account.Create("6900", "Loss on Disposal", AccountType.Expense, isPostingAccount: true);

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

    private CreateFixedAssetCommandHandler CreateAssetHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private RunDepreciationCommandHandler DepreciationHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private DisposeFixedAssetCommandHandler DisposeHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private GetFixedAssetReconciliationQueryHandler ReconciliationHandler() => new(_fixture.DbContext);

    private async Task<Guid> RegisterAssetAsync(string code)
    {
        var created = await CreateAssetHandler().Handle(
            new CreateFixedAssetCommand(
                code, "Delivery Van", "SN-001", _assetAccountId, _accumulatedDepreciationAccountId, _depreciationExpenseAccountId,
                new DateOnly(2026, 1, 1), 11000m, 2000m, 9, new DateOnly(2026, 1, 1)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        return created.Value;
    }

    [Fact]
    public async Task Handle_RegisteredAndDepreciatedAsset_SubledgerMatchesGlWithNoDifference()
    {
        var assetId = await RegisterAssetAsync("FA1");

        // Registering posts nothing (acquisition assumed already recorded elsewhere) -- but the
        // reconciliation still expects the acquisition cost to already be sitting in the Asset
        // account's own GL balance, the same as a real acquisition entry made outside this system.
        await PostManualAcquisitionAsync(_assetAccountId, 11000m);

        await DepreciationHandler().Handle(new RunDepreciationCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 31)), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ReconciliationHandler().Handle(new GetFixedAssetReconciliationQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var assetLine = result.Value.Lines.Single(l => l.AccountId == _assetAccountId);
        var contraLine = result.Value.Lines.Single(l => l.AccountId == _accumulatedDepreciationAccountId);
        Assert.Equal(11000m, assetLine.SubledgerBalance);
        Assert.Equal(0m, assetLine.Difference);
        Assert.Equal(-1000m, contraLine.SubledgerBalance); // (11000-2000)/9 = 1000, credited -- negative in Debit-minus-Credit terms.
        Assert.Equal(0m, contraLine.Difference);
        Assert.Equal(0m, result.Value.TotalDifference);
    }

    [Fact]
    public async Task Handle_AManualOffBooksEntryAgainstTheAssetAccount_ExposesARealDifference()
    {
        var assetId = await RegisterAssetAsync("FA1");
        await PostManualAcquisitionAsync(_assetAccountId, 11000m);
        _fixture.DbContext.ChangeTracker.Clear();

        // Someone posts a manual JE against the Asset account that bypasses the Fixed Asset module
        // entirely -- the register still says 11000, but the GL now says 11500.
        await PostManualAcquisitionAsync(_assetAccountId, 500m);

        var result = await ReconciliationHandler().Handle(new GetFixedAssetReconciliationQuery(), CancellationToken.None);

        var assetLine = result.Value.Lines.Single(l => l.AccountId == _assetAccountId);
        Assert.Equal(11000m, assetLine.SubledgerBalance);
        Assert.Equal(11500m, assetLine.GlBalance);
        Assert.Equal(-500m, assetLine.Difference);
    }

    [Fact]
    public async Task Handle_ADisposedAsset_IsExcludedFromTheSubledgerSide()
    {
        var assetId = await RegisterAssetAsync("FA1");
        await PostManualAcquisitionAsync(_assetAccountId, 11000m);
        _fixture.DbContext.ChangeTracker.Clear();

        var disposed = await DisposeHandler().Handle(
            new DisposeFixedAssetCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 31), _lossOnDisposalAccountId, "Scrapped"), CancellationToken.None);
        Assert.True(disposed.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ReconciliationHandler().Handle(new GetFixedAssetReconciliationQuery(), CancellationToken.None);

        // The disposed asset contributes nothing to either side any more: excluded from the
        // subledger sum, and its own Dispose posting already zeroed out the Asset account's GL
        // balance (Cr the full 11000 it was Dr'd for at acquisition).
        Assert.DoesNotContain(result.Value.Lines, l => l.AccountId == _assetAccountId);
    }

    private async Task PostManualAcquisitionAsync(Guid assetAccountId, decimal amount)
    {
        var equity = await GetOrCreateEquityAccountAsync();
        var entry = JournalEntry.Create(id => $"JE-{id:N}", _fiscalPeriodId, new DateOnly(2026, 1, 1));
        entry.AddLine(JournalEntryLine.Create(assetAccountId, amount, 0m, "USD", 1m, amount, 0m));
        entry.AddLine(JournalEntryLine.Create(equity, 0m, amount, "USD", 1m, 0m, amount));
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);
        _fixture.DbContext.JournalEntries.Add(entry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private Guid? _equityAccountId;

    private async Task<Guid> GetOrCreateEquityAccountAsync()
    {
        if (_equityAccountId is { } existing)
            return existing;

        var equity = Account.Create("3000", "Owner Equity", AccountType.Equity, isPostingAccount: true);
        _fixture.DbContext.Accounts.Add(equity);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
        _equityAccountId = equity.Id;
        return equity.Id;
    }

    public void Dispose() => _fixture.Dispose();
}
