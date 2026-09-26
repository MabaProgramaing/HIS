using GreenLand.Application.Features.Billing.FixedAssets.Commands.CreateFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.RecordAssetImpairment;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.RevalueFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.RunDepreciation;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.SplitFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.TransferFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Queries.ListFixedAssets;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.FixedAssets;

/// <summary>Proves a split preserves the original's total booked value across its new children with
/// zero Journal Entry (the GL balance for the shared asset account is unaffected -- only the
/// subledger allocation changes), and that it is deliberately refused once any depreciation,
/// impairment, or revaluation history already exists, since there would be no principled way to
/// reattribute those existing ledger rows across the new children.</summary>
public class SplitFixedAssetLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _assetAccountId;
    private readonly Guid _accumulatedDepreciationAccountId;
    private readonly Guid _depreciationExpenseAccountId;
    private readonly Guid _revaluationAccountId;
    private readonly Guid _impairmentLossAccountId;
    private readonly Guid _costCenterId;

    public SplitFixedAssetLifecycleTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        var assetAccount = Account.Create("1500", "Equipment", AccountType.Asset, isPostingAccount: true);
        var accumulatedDepreciationAccount = Account.Create("1590", "Accumulated Depreciation - Equipment", AccountType.Asset, isPostingAccount: true);
        var depreciationExpenseAccount = Account.Create("6100", "Depreciation Expense", AccountType.Expense, isPostingAccount: true);
        var revaluationAccount = Account.Create("3900", "Revaluation Adjustment", AccountType.Equity, isPostingAccount: true);
        var impairmentLossAccount = Account.Create("6920", "Impairment Loss", AccountType.Expense, isPostingAccount: true);
        var costCenter = CostCenter.Create("CC1", "Warehouse");

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(assetAccount, accumulatedDepreciationAccount, depreciationExpenseAccount, revaluationAccount, impairmentLossAccount);
        _fixture.DbContext.BillingCostCenters.Add(costCenter);
        _fixture.DbContext.SaveChanges();

        _fiscalPeriodId = january.Id;
        _assetAccountId = assetAccount.Id;
        _accumulatedDepreciationAccountId = accumulatedDepreciationAccount.Id;
        _depreciationExpenseAccountId = depreciationExpenseAccount.Id;
        _revaluationAccountId = revaluationAccount.Id;
        _impairmentLossAccountId = impairmentLossAccount.Id;
        _costCenterId = costCenter.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateFixedAssetCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private SplitFixedAssetCommandHandler SplitHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);
    private RunDepreciationCommandHandler DepreciationHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private RecordAssetImpairmentCommandHandler ImpairmentHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private RevalueFixedAssetCommandHandler RevalueHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private TransferFixedAssetCommandHandler TransferHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);
    private ListFixedAssetsQueryHandler ListHandler() => new(_fixture.DbContext);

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

    private static IReadOnlyList<SplitFixedAssetPart> TwoParts(decimal costA = 7000m, decimal costB = 5000m) =>
    [
        new("FA1-CHASSIS", "Delivery Van (Chassis)", null, costA, 0m, 12, new DateOnly(2026, 1, 1)),
        new("FA1-ENGINE", "Delivery Van (Engine)", null, costB, 0m, 6, new DateOnly(2026, 1, 1))
    ];

    [Fact]
    public async Task Split_ValidParts_CreatesChildrenAndDisposesOriginal()
    {
        var assetId = await CreateAssetAsync(cost: 12000m);

        var result = await SplitHandler().Handle(new SplitFixedAssetCommand(assetId, TwoParts()), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);

        var assets = (await ListHandler().Handle(new ListFixedAssetsQuery(), CancellationToken.None)).Value;

        var original = assets.Single(a => a.Id == assetId);
        Assert.Equal("Disposed", original.Status);

        var chassis = assets.Single(a => a.Code == "FA1-CHASSIS");
        var engine = assets.Single(a => a.Code == "FA1-ENGINE");
        Assert.Equal(7000m, chassis.AcquisitionCost);
        Assert.Equal(5000m, engine.AcquisitionCost);
        Assert.Equal(assetId, chassis.SplitFromFixedAssetId);
        Assert.Equal(assetId, engine.SplitFromFixedAssetId);
        Assert.Equal("Active", chassis.Status);
        Assert.Equal("Active", engine.Status);

        // Total booked value across the two children matches the original exactly -- nothing lost or gained.
        Assert.Equal(12000m, chassis.AcquisitionCost + engine.AcquisitionCost);
    }

    [Fact]
    public async Task Split_ChildrenInheritAccountsAndCostCenterFromOriginal()
    {
        var assetId = await CreateAssetAsync(cost: 12000m);
        var transferResult = await TransferHandler().Handle(new TransferFixedAssetCommand(assetId, _costCenterId), CancellationToken.None);
        Assert.True(transferResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await SplitHandler().Handle(new SplitFixedAssetCommand(assetId, TwoParts()), CancellationToken.None);
        Assert.True(result.IsSuccess);

        var assets = (await ListHandler().Handle(new ListFixedAssetsQuery(), CancellationToken.None)).Value;
        var chassis = assets.Single(a => a.Code == "FA1-CHASSIS");

        Assert.Equal(_assetAccountId, chassis.AssetAccountId);
        Assert.Equal(_accumulatedDepreciationAccountId, chassis.AccumulatedDepreciationAccountId);
        Assert.Equal(_depreciationExpenseAccountId, chassis.DepreciationExpenseAccountId);
        Assert.Equal(_costCenterId, chassis.CostCenterId);
    }

    [Fact]
    public async Task Split_NoJournalEntryPosted()
    {
        var assetId = await CreateAssetAsync(cost: 12000m);

        var result = await SplitHandler().Handle(new SplitFixedAssetCommand(assetId, TwoParts()), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(_fixture.DbContext.JournalEntries);
    }

    [Fact]
    public async Task Split_PartsCostDoesNotSumToOriginal_ReturnsValidationError()
    {
        var assetId = await CreateAssetAsync(cost: 12000m);

        var result = await SplitHandler().Handle(new SplitFixedAssetCommand(assetId, TwoParts(costA: 7000m, costB: 4000m)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FixedAsset.SplitCostMismatch", result.FirstError.Code);
    }

    [Fact]
    public async Task Split_AfterDepreciationAlreadyRun_ReturnsHasHistoryError()
    {
        var assetId = await CreateAssetAsync(cost: 12000m);
        var runResult = await DepreciationHandler().Handle(new RunDepreciationCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 31)), CancellationToken.None);
        Assert.True(runResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await SplitHandler().Handle(new SplitFixedAssetCommand(assetId, TwoParts()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FixedAsset.HasHistory", result.FirstError.Code);
    }

    [Fact]
    public async Task Split_AfterImpairmentAlreadyRecorded_ReturnsHasHistoryError()
    {
        var assetId = await CreateAssetAsync(cost: 12000m);
        var impairResult = await ImpairmentHandler().Handle(
            new RecordAssetImpairmentCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 10), 1000m, _impairmentLossAccountId, null),
            CancellationToken.None);
        Assert.True(impairResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await SplitHandler().Handle(new SplitFixedAssetCommand(assetId, TwoParts()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FixedAsset.HasHistory", result.FirstError.Code);
    }

    [Fact]
    public async Task Split_AfterRevaluationAlreadyPosted_ReturnsHasHistoryError()
    {
        var assetId = await CreateAssetAsync(cost: 12000m);
        var revalueResult = await RevalueHandler().Handle(
            new RevalueFixedAssetCommand(assetId, _fiscalPeriodId, new DateOnly(2026, 1, 5), 1000m, _revaluationAccountId, null),
            CancellationToken.None);
        Assert.True(revalueResult.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await SplitHandler().Handle(new SplitFixedAssetCommand(assetId, TwoParts()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FixedAsset.HasHistory", result.FirstError.Code);
    }

    [Fact]
    public async Task Split_AlreadyDisposedAsset_ReturnsNotActiveError()
    {
        var assetId = await CreateAssetAsync(cost: 12000m);
        var asset = await _fixture.DbContext.FixedAssets.FindAsync(assetId);
        asset!.MarkDisposed();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await SplitHandler().Handle(new SplitFixedAssetCommand(assetId, TwoParts()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FixedAsset.NotActive", result.FirstError.Code);
    }

    [Fact]
    public async Task Split_PartCodeCollidesWithOriginalsOwnCode_ReturnsCodeTakenError()
    {
        // The original's own row (code "FA1") still exists at split time -- Disposed assets never
        // free their code up, the same reasoning Write-Off/Sale already establish.
        var assetId = await CreateAssetAsync(cost: 12000m);

        var parts = new List<SplitFixedAssetPart>(TwoParts())
        {
            [0] = new SplitFixedAssetPart("FA1", "Delivery Van (Chassis)", null, 7000m, 0m, 12, new DateOnly(2026, 1, 1))
        };

        var result = await SplitHandler().Handle(new SplitFixedAssetCommand(assetId, parts), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FixedAsset.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
