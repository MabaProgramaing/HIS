using GreenLand.Application.Features.Billing.FixedAssets;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.CreateFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.MergeFixedAssets;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.SplitFixedAsset;
using GreenLand.Application.Features.Billing.FixedAssets.Commands.RunDepreciation;
using GreenLand.Application.Features.Billing.FixedAssets.Queries.ListDepreciationEntries;
using GreenLand.Application.Features.Billing.FixedAssets.Queries.ListFixedAssets;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.FixedAssets;

/// <summary>
/// Spec §38: how an asset's depreciable amount is spread over its life. Whatever the method, the total charged is exactly cost less
/// residual value by the end of the asset's life and never more.
/// </summary>
public class DepreciationMethodsTests : IDisposable
{
    private static FixedAsset Asset(
        DepreciationMethod method, decimal cost = 12_000m, decimal residual = 0m, int lifeMonths = 60, decimal? units = null) =>
        FixedAsset.Create(
            "FA-1", "Machine", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 1, 1), cost, residual, lifeMonths,
            new DateOnly(2026, 1, 1), depreciationMethod: method, totalExpectedUnits: units);

    /// <summary>Runs the whole life month by month the way real runs accumulate, returning each month's charge.</summary>
    private static List<decimal> Schedule(FixedAsset asset, int months, decimal impairmentAfterFirst = 0m)
    {
        var charges = new List<decimal>();
        decimal accumulated = 0m, impaired = 0m;

        for (var period = 0; period < months; period++)
        {
            var charge = DepreciationCalculator.Next(asset, accumulated, impaired, period).Amount;

            if (charge > 0)
            {
                charges.Add(charge);
                accumulated += charge;
            }

            if (period == 0)
                impaired += impairmentAfterFirst;
        }

        return charges;
    }

    // ------------------------------------------------------------------ the calculator

    [Fact]
    public void StraightLine_IsTheSameEveryMonth()
    {
        var charges = Schedule(Asset(DepreciationMethod.StraightLine), 60);

        Assert.All(charges, c => Assert.Equal(200m, c));
        Assert.Equal(12_000m, charges.Sum());
    }

    [Fact]
    public void DoubleDeclining_StartsAtTwiceTheStraightLineRate_AndFallsAway()
    {
        var charges = Schedule(Asset(DepreciationMethod.DoubleDecliningBalance), 60);

        // 12,000 x 2 / 60 months = 400 in the first month (40% a year), then 400 x (1 - 1/30) each month after.
        Assert.Equal(400m, charges[0]);
        Assert.Equal(386.6667m, charges[1]);
        Assert.True(charges[1] < charges[0]);
        Assert.True(charges[10] < charges[1]);
    }

    [Fact]
    public void DecliningBalance_UsesOneAndAHalfTimesTheStraightLineRate()
    {
        var charges = Schedule(Asset(DepreciationMethod.DecliningBalance), 60);

        Assert.Equal(300m, charges[0]);
    }

    [Theory]
    [InlineData(DepreciationMethod.DecliningBalance)]
    [InlineData(DepreciationMethod.DoubleDecliningBalance)]
    public void ADecliningBalanceAsset_IsFullyDepreciatedByTheEndOfItsLife_NeverBeforeNeverPast(DepreciationMethod method)
    {
        var asset = Asset(method, cost: 12_000m, residual: 1_500m, lifeMonths: 60);

        var charges = Schedule(asset, 60);

        Assert.Equal(10_500m, charges.Sum());
        Assert.Equal(60, charges.Count);
        Assert.All(charges, c => Assert.True(c > 0));

        // And nothing more after the last month.
        Assert.Equal(0m, DepreciationCalculator.Next(asset, charges.Sum(), 0m, 60).Amount);
    }

    /// <summary>The switch to straight-line is what stops the tail: past the crossover the charge is the level remainder.</summary>
    [Fact]
    public void LateInTheLife_ADecliningBalanceAssetSwitchesToStraightLineOverTheRemainingMonths()
    {
        var asset = Asset(DepreciationMethod.DoubleDecliningBalance, cost: 12_000m, residual: 0m, lifeMonths: 60);

        var charges = Schedule(asset, 60);
        var lastFive = charges.TakeLast(5).ToList();

        Assert.All(lastFive, c => Assert.Equal(lastFive[0], c, 3));
    }

    [Theory]
    [InlineData(DepreciationMethod.StraightLine)]
    [InlineData(DepreciationMethod.DecliningBalance)]
    [InlineData(DepreciationMethod.DoubleDecliningBalance)]
    public void AnImpairment_ReducesWhatIsLeftToDepreciate_SoTheTotalNeverPassesTheResidualValue(DepreciationMethod method)
    {
        var asset = Asset(method, cost: 12_000m, residual: 2_000m, lifeMonths: 24);

        var charges = Schedule(asset, 24, impairmentAfterFirst: 3_000m);

        // 12,000 - 2,000 residual - 3,000 impaired = at most 7,000 of depreciation in all.
        Assert.True(charges.Sum() <= 7_000m);
        Assert.Equal(7_000m, charges.Sum(), 2);
    }

    [Fact]
    public void UnitsOfProduction_ChargesInProportionToUse()
    {
        var asset = Asset(DepreciationMethod.UnitsOfProduction, cost: 10_000m, residual: 1_000m, units: 90_000m);

        Assert.Equal(900m, DepreciationCalculator.Next(asset, 0m, 0m, 0, unitsThisPeriod: 9_000m).Amount);
        Assert.Equal(100m, DepreciationCalculator.Next(asset, 900m, 0m, 1, unitsThisPeriod: 1_000m, unitsUsedSoFar: 9_000m).Amount);
    }

    [Fact]
    public void UnitsOfProduction_NeedsTheUnits_AndRefusesMoreThanTheAssetWasExpectedToGive()
    {
        var asset = Asset(DepreciationMethod.UnitsOfProduction, cost: 10_000m, residual: 0m, units: 1_000m);

        Assert.NotNull(DepreciationCalculator.Next(asset, 0m, 0m, 0).Problem);
        Assert.NotNull(DepreciationCalculator.Next(asset, 0m, 0m, 0, unitsThisPeriod: 0m).Problem);
        Assert.NotNull(DepreciationCalculator.Next(asset, 0m, 0m, 0, unitsThisPeriod: -5m).Problem);

        var over = DepreciationCalculator.Next(asset, 9_000m, 0m, 9, unitsThisPeriod: 200m, unitsUsedSoFar: 900m);
        Assert.Contains("exceed", over.Problem);
    }

    [Fact]
    public void AFullyDepreciatedAsset_ChargesNothing_UnderEveryMethod()
    {
        foreach (var method in Enum.GetValues<DepreciationMethod>())
        {
            var asset = Asset(method, cost: 10_000m, residual: 1_000m, units: method == DepreciationMethod.UnitsOfProduction ? 100m : null);

            Assert.Equal(0m, DepreciationCalculator.Next(asset, 9_000m, 0m, 100, unitsThisPeriod: 5m).Amount);
        }
    }

    // ------------------------------------------------------------------ the entity

    [Fact]
    public void AnAsset_DefaultsToStraightLine_AndTheMethodRulesAreEnforced()
    {
        Assert.Equal(DepreciationMethod.StraightLine, Asset(DepreciationMethod.StraightLine).DepreciationMethod);
        Assert.Throws<ArgumentException>(() => Asset(DepreciationMethod.UnitsOfProduction));
        Assert.Throws<ArgumentException>(() => Asset(DepreciationMethod.UnitsOfProduction, units: 0m));
        Assert.Throws<ArgumentException>(() => Asset(DepreciationMethod.DoubleDecliningBalance, units: 100m));
        Assert.Throws<ArgumentOutOfRangeException>(() => Asset((DepreciationMethod)99));
        Assert.Equal(1_000m, Asset(DepreciationMethod.UnitsOfProduction, units: 1_000m).TotalExpectedUnits);
    }

    [Fact]
    public void TheFactors_AreOneAndAHalf_AndTwo_OnlyForTheDecliningMethods()
    {
        Assert.Equal(1.5m, DepreciationMethod.DecliningBalance.DecliningFactor());
        Assert.Equal(2m, DepreciationMethod.DoubleDecliningBalance.DecliningFactor());
        Assert.Null(DepreciationMethod.StraightLine.DecliningFactor());
        Assert.Null(DepreciationMethod.UnitsOfProduction.DecliningFactor());
    }

    // ------------------------------------------------------------------ through the real handlers

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _periodId;
    private readonly Guid _assetAccountId;
    private readonly Guid _accumulatedId;
    private readonly Guid _expenseId;

    public DepreciationMethodsTests()
    {
        var year = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(year.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var asset = Account.Create("1500", "Equipment", AccountType.Asset, isPostingAccount: true);
        var accumulated = Account.Create("1590", "Accumulated Depreciation", AccountType.Asset, isPostingAccount: true);
        var expense = Account.Create("6100", "Depreciation Expense", AccountType.Expense, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true));
        _fixture.DbContext.FiscalYears.Add(year);
        _fixture.DbContext.FiscalPeriods.Add(period);
        _fixture.DbContext.Accounts.AddRange(asset, accumulated, expense);
        _fixture.DbContext.SaveChanges();

        _periodId = period.Id;
        _assetAccountId = asset.Id;
        _accumulatedId = accumulated.Id;
        _expenseId = expense.Id;
        _fixture.DbContext.ChangeTracker.Clear();
    }

    public void Dispose() => _fixture.Dispose();

    private async Task<Guid> RegisterAsync(DepreciationMethod method, decimal? units = null, int lifeMonths = 60)
    {
        var result = await new CreateFixedAssetCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateFixedAssetCommand(
                "FA-" + Guid.NewGuid().ToString("N")[..6], "Machine", null, _assetAccountId, _accumulatedId, _expenseId,
                new DateOnly(2026, 1, 1), 12_000m, 0m, lifeMonths, new DateOnly(2026, 1, 1), method, units),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    private Task<GreenLand.Application.Common.Models.Result<Guid>> RunAsync(Guid assetId, int monthOffset, decimal? units = null) =>
        new RunDepreciationCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider()).Handle(
            new RunDepreciationCommand(assetId, _periodId, new DateOnly(2026, 1, 31).AddMonths(monthOffset), units), CancellationToken.None);

    [Fact]
    public async Task ADoubleDecliningAsset_PostsTheCalculatedAmount_AndShowsWhatTheNextRunWillCharge()
    {
        var id = await RegisterAsync(DepreciationMethod.DoubleDecliningBalance);

        var listed = (await new ListFixedAssetsQueryHandler(_fixture.DbContext).Handle(new ListFixedAssetsQuery(), default)).Value.Single();
        Assert.Equal("DoubleDecliningBalance", listed.DepreciationMethod);
        Assert.Equal(400m, listed.NextDepreciationAmount);

        Assert.True((await RunAsync(id, 0)).IsSuccess);
        Assert.True((await RunAsync(id, 1)).IsSuccess);

        var entries = (await _fixture.DbContext.DepreciationEntries.AsNoTracking().OrderBy(e => e.Id).ToListAsync()).Select(e => e.Amount).ToArray();
        Assert.Equal([400m, 386.6667m], entries);

        _fixture.DbContext.ChangeTracker.Clear();
        var after = (await new ListFixedAssetsQueryHandler(_fixture.DbContext).Handle(new ListFixedAssetsQuery(), default)).Value.Single();
        Assert.Equal(12_000m - 786.6667m, after.NetBookValue);
        Assert.Equal(373.7778m, after.NextDepreciationAmount);
    }

    [Fact]
    public async Task AUnitsOfProductionAsset_NeedsUnitsToRun_RecordsThem_AndStopsAtTheExpectedTotal()
    {
        var id = await RegisterAsync(DepreciationMethod.UnitsOfProduction, units: 1_000m);

        var missing = await RunAsync(id, 0);
        Assert.Equal("Depreciation.Invalid", missing.FirstError.Code);
        Assert.Contains("units", missing.FirstError.Message);

        Assert.True((await RunAsync(id, 0, units: 250m)).IsSuccess);   // 12,000 x 250/1,000 = 3,000
        Assert.True((await RunAsync(id, 1, units: 500m)).IsSuccess);   // 6,000

        var entries = await _fixture.DbContext.DepreciationEntries.AsNoTracking().OrderBy(e => e.Id).ToListAsync();
        Assert.Equal([3_000m, 6_000m], entries.Select(e => e.Amount).ToArray());
        Assert.Equal([250m, 500m], entries.Select(e => e.Units!.Value).ToArray());

        var tooMany = await RunAsync(id, 2, units: 300m);   // 1,050 in all against 1,000 expected
        Assert.Contains("exceed", tooMany.FirstError.Message);

        Assert.True((await RunAsync(id, 2, units: 250m)).IsSuccess);
        Assert.Equal(12_000m, (await _fixture.DbContext.DepreciationEntries.AsNoTracking().ToListAsync()).Sum(e => e.Amount));

        var listed = (await new ListDepreciationEntriesQueryHandler(_fixture.DbContext).Handle(new ListDepreciationEntriesQuery(id), default)).Value;
        Assert.Equal(3, listed.Count);
        Assert.All(listed, e => Assert.NotNull(e.Units));
    }

    [Fact]
    public async Task UnitsAreIgnoredForOtherMethods_AndAMethodThatNeedsUnitsCannotBeRegisteredWithout()
    {
        var straight = await RegisterAsync(DepreciationMethod.StraightLine);
        Assert.True((await RunAsync(straight, 0, units: 999m)).IsSuccess);
        Assert.Null((await _fixture.DbContext.DepreciationEntries.AsNoTracking().SingleAsync()).Units);

        var noUnits = await new CreateFixedAssetCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateFixedAssetCommand("FA-X", "Machine", null, _assetAccountId, _accumulatedId, _expenseId,
                new DateOnly(2026, 1, 1), 12_000m, 0m, 60, new DateOnly(2026, 1, 1), DepreciationMethod.UnitsOfProduction, null),
            CancellationToken.None);
        Assert.Equal("FixedAsset.Invalid", noUnits.FirstError.Code);
    }

    // ------------------------------------------------------------------ split and merge keep the method honest

    [Fact]
    public async Task SplittingADecliningAsset_GivesEachPartTheSameMethod_ButAUnitsAssetCannotBeSplit()
    {
        var declining = await RegisterAsync(DepreciationMethod.DoubleDecliningBalance);
        var split = await new SplitFixedAssetCommandHandler(_fixture.DbContext, _fixture.UnitOfWork).Handle(
            new SplitFixedAssetCommand(declining, [
                new("FA-P1", "Part 1", null, 7_000m, 0m, 12, new DateOnly(2026, 1, 1)),
                new("FA-P2", "Part 2", null, 5_000m, 0m, 6, new DateOnly(2026, 1, 1))]),
            CancellationToken.None);

        Assert.True(split.IsSuccess, split.IsFailure ? split.FirstError.Message : null);
        var parts = await _fixture.DbContext.FixedAssets.AsNoTracking().Where(a => a.SplitFromFixedAssetId == declining).ToListAsync();
        Assert.All(parts, p => Assert.Equal(DepreciationMethod.DoubleDecliningBalance, p.DepreciationMethod));

        var units = await RegisterAsync(DepreciationMethod.UnitsOfProduction, units: 1_000m);
        var refused = await new SplitFixedAssetCommandHandler(_fixture.DbContext, _fixture.UnitOfWork).Handle(
            new SplitFixedAssetCommand(units, [
                new("FA-U1", "Part 1", null, 7_000m, 0m, 12, new DateOnly(2026, 1, 1)),
                new("FA-U2", "Part 2", null, 5_000m, 0m, 6, new DateOnly(2026, 1, 1))]),
            CancellationToken.None);
        Assert.Equal("FixedAsset.SplitUnitsOfProduction", refused.FirstError.Code);
    }

    [Fact]
    public async Task MergingAssets_NeedsTheSameMethod_AndKeepsIt_AndAUnitsAssetCannotBeMerged()
    {
        var a = await RegisterAsync(DepreciationMethod.DecliningBalance);
        var b = await RegisterAsync(DepreciationMethod.StraightLine);
        var handler = new MergeFixedAssetsCommandHandler(_fixture.DbContext, _fixture.UnitOfWork);
        MergeFixedAssetsCommand Merge(string code, params Guid[] ids) =>
            new(ids, code, "Merged", null, new DateOnly(2026, 1, 1), 0m, 12, new DateOnly(2026, 1, 1));

        Assert.Equal("FixedAsset.MergeMethodMismatch", (await handler.Handle(Merge("FA-M1", a, b), default)).FirstError.Code);

        var c = await RegisterAsync(DepreciationMethod.DecliningBalance);
        var merged = await handler.Handle(Merge("FA-M2", a, c), default);
        Assert.True(merged.IsSuccess, merged.IsFailure ? merged.FirstError.Message : null);
        Assert.Equal(DepreciationMethod.DecliningBalance, (await _fixture.DbContext.FixedAssets.AsNoTracking().SingleAsync(x => x.Id == merged.Value)).DepreciationMethod);

        var u1 = await RegisterAsync(DepreciationMethod.UnitsOfProduction, units: 100m);
        var u2 = await RegisterAsync(DepreciationMethod.UnitsOfProduction, units: 100m);
        Assert.Equal("FixedAsset.MergeMethodMismatch", (await handler.Handle(Merge("FA-M3", u1, u2), default)).FirstError.Code);
    }
}
