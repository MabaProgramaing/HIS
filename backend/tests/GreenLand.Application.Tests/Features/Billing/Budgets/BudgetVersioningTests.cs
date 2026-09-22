using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Features.Billing.Budgets;
using GreenLand.Application.Features.Billing.Budgets.Commands.AddBudgetLine;
using GreenLand.Application.Features.Billing.Budgets.Commands.CreateBudget;
using GreenLand.Application.Features.Billing.Budgets.Commands.CreateBudgetVersion;
using GreenLand.Application.Features.Billing.Budgets.Commands.RemoveBudgetLine;
using GreenLand.Application.Features.Billing.Budgets.Commands.SetBudgetLineAmount;
using GreenLand.Application.Features.Billing.Budgets.Queries.ListBudgets;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Budgets;

/// <summary>
/// Spec §52: Original, Revised and Forecast budgets. A revision replaces the budget it revises for control and reporting; a
/// forecast is only ever an estimate. An original is fixed once approved -- change the plan by revising it, not by editing it.
/// </summary>
public class BudgetVersioningTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _yearId;
    private readonly Guid _periodId;
    private readonly Guid _expenseId;

    public BudgetVersioningTests()
    {
        var year = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(year.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var expense = Account.Create("6100", "IT Expense", AccountType.Expense, isPostingAccount: true);

        _fixture.DbContext.FiscalYears.Add(year);
        _fixture.DbContext.FiscalPeriods.Add(period);
        _fixture.DbContext.Accounts.Add(expense);
        _fixture.DbContext.SaveChanges();

        _yearId = year.Id;
        _periodId = period.Id;
        _expenseId = expense.Id;
    }

    public void Dispose() => _fixture.Dispose();

    private CreateBudgetCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private AddBudgetLineCommandHandler AddLineHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);
    private CreateBudgetVersionCommandHandler VersionHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private SetBudgetLineAmountCommandHandler SetAmountHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);
    private RemoveBudgetLineCommandHandler RemoveLineHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private async Task<Guid> CreateOriginalAsync(decimal amount = 1_000m, string code = "OPEX-2026")
    {
        var budget = (await CreateHandler().Handle(new CreateBudgetCommand(code, "Operating", _yearId), CancellationToken.None)).Value;
        var line = (await AddLineHandler().Handle(new AddBudgetLineCommand(budget, _expenseId, null, _periodId, amount), CancellationToken.None)).Value;

        return budget;
    }

    private async Task<Guid> LineIdAsync(Guid budgetId) =>
        (await _fixture.DbContext.BudgetLines.AsNoTracking().SingleAsync(l => l.BudgetId == budgetId)).Id;

    // ------------------------------------------------------------------ the entity

    [Fact]
    public void ANewBudget_IsAnOriginal_AndItsLinesAreNotEditable()
    {
        var budget = Budget.Create("B1", "Budget", Guid.NewGuid());

        Assert.Equal(BudgetVersion.Original, budget.Version);
        Assert.False(budget.LinesAreEditable);
        Assert.Null(budget.SourceBudgetId);
        Assert.Throws<InvalidOperationException>(budget.EnsureLinesEditable);
    }

    [Fact]
    public void ARevisionOrForecast_CopiesEveryLine_AndIsEditable()
    {
        var source = Budget.Create("B1", "Budget", Guid.NewGuid());
        source.AddLine(Guid.NewGuid(), null, Guid.NewGuid(), 500m);
        source.AddLine(Guid.NewGuid(), null, Guid.NewGuid(), 300m);

        var revision = Budget.CreateVersion("B1-REV1", "Budget (revised)", source, BudgetVersion.Revised);

        Assert.Equal(BudgetVersion.Revised, revision.Version);
        Assert.Equal(source.Id, revision.SourceBudgetId);
        Assert.True(revision.LinesAreEditable);
        Assert.Equal(source.FiscalYearId, revision.FiscalYearId);
        Assert.Equal([500m, 300m], revision.Lines.Select(l => l.BudgetedAmount).ToArray());
        Assert.Empty(source.Lines.Intersect(revision.Lines));
    }

    [Fact]
    public void CreatingAVersion_RefusesOriginal_AndRefusesBuildingOnAForecast()
    {
        var source = Budget.Create("B1", "Budget", Guid.NewGuid());

        Assert.Throws<ArgumentException>(() => Budget.CreateVersion("B2", "Budget", source, BudgetVersion.Original));

        var forecast = Budget.CreateVersion("B1-FC1", "Forecast", source, BudgetVersion.Forecast);
        Assert.Throws<InvalidOperationException>(() => Budget.CreateVersion("B1-FC2", "Forecast of forecast", forecast, BudgetVersion.Forecast));
    }

    [Fact]
    public void EditingLines_OnAnOriginal_IsRefused_ButWorksOnARevisionAndAForecast()
    {
        var original = Budget.Create("B1", "Budget", Guid.NewGuid());
        var line = original.AddLine(Guid.NewGuid(), null, Guid.NewGuid(), 500m);

        Assert.Throws<InvalidOperationException>(() => original.SetLineAmount(line.Id, 600m));

        var revision = Budget.CreateVersion("B1-REV1", "Revised", original, BudgetVersion.Revised);
        var revisedLine = revision.Lines.Single();
        revision.SetLineAmount(revisedLine.Id, 700m);
        Assert.Equal(700m, revision.Lines.Single().BudgetedAmount);

        Assert.Throws<InvalidOperationException>(() => revision.SetLineAmount(Guid.NewGuid(), 1m));
    }

    // ------------------------------------------------------------------ which budgets control

    [Fact]
    public void ControllingIds_ExcludesForecastsAndWhateverHasBeenRevised()
    {
        var original = Budget.Create("B1", "Budget", Guid.NewGuid());
        var revision = Budget.CreateVersion("B1-REV1", "Revised", original, BudgetVersion.Revised);
        var forecast = Budget.CreateVersion("B1-FC1", "Forecast", original, BudgetVersion.Forecast);
        var unrelated = Budget.Create("B2", "Other", Guid.NewGuid());

        var controlling = BudgetVersioning.ControllingIds([original, revision, forecast, unrelated]);

        Assert.Equal([revision.Id, unrelated.Id], controlling.OrderBy(id => id == revision.Id ? 0 : 1).ToArray());
        Assert.DoesNotContain(original.Id, controlling);
        Assert.DoesNotContain(forecast.Id, controlling);
    }

    [Fact]
    public void SupersededIds_IsOnlyWhatARevisionReplaces()
    {
        var original = Budget.Create("B1", "Budget", Guid.NewGuid());
        var revision = Budget.CreateVersion("B1-REV1", "Revised", original, BudgetVersion.Revised);
        var forecast = Budget.CreateVersion("B1-FC1", "Forecast", original, BudgetVersion.Forecast);

        var superseded = BudgetVersioning.SupersededIds([original, revision, forecast]);

        Assert.Equal([original.Id], superseded.ToArray());
    }

    // ------------------------------------------------------------------ through the real handlers, into Budget Control

    [Fact]
    public async Task ARevision_ReplacesTheOriginalForBudgetControl_NotAddsToIt()
    {
        var original = await CreateOriginalAsync(1_000m);
        var revisionId = (await VersionHandler().Handle(
            new CreateBudgetVersionCommand(original, BudgetVersion.Revised, "OPEX-2026-REV1", "Operating (revised)"), CancellationToken.None)).Value;
        await SetAmountHandler().Handle(new SetBudgetLineAmountCommand(revisionId, await LineIdAsync(revisionId), 1_500m), CancellationToken.None);

        var entry = JournalEntry.Create(id => $"JE-{id:N}", _periodId, new DateOnly(2026, 1, 15));
        entry.AddLine(JournalEntryLine.Create(_expenseId, 1_500m, 0m, "USD", 1m, 1_500m, 0m));
        entry.AddLine(JournalEntryLine.Create(Guid.NewGuid(), 0m, 1_500m, "USD", 1m, 0m, 1_500m));

        // Exactly the revised 1,500 limit -- if the original's 1,000 still counted too, this would be refused as 2,500 over budget.
        Assert.Null(await BudgetControlCheck.FindFirstViolationAsync(_fixture.DbContext, entry, CancellationToken.None));
    }

    [Fact]
    public async Task AForecast_NeverControlsSpending_EvenWhenItsAmountIsLower()
    {
        var original = await CreateOriginalAsync(1_000m);
        var forecastId = (await VersionHandler().Handle(
            new CreateBudgetVersionCommand(original, BudgetVersion.Forecast, "OPEX-2026-FC1", "Operating (forecast)"), CancellationToken.None)).Value;
        await SetAmountHandler().Handle(new SetBudgetLineAmountCommand(forecastId, await LineIdAsync(forecastId), 200m), CancellationToken.None);

        var entry = JournalEntry.Create(id => $"JE-{id:N}", _periodId, new DateOnly(2026, 1, 15));
        entry.AddLine(JournalEntryLine.Create(_expenseId, 1_000m, 0m, "USD", 1m, 1_000m, 0m));
        entry.AddLine(JournalEntryLine.Create(Guid.NewGuid(), 0m, 1_000m, "USD", 1m, 0m, 1_000m));

        // Still governed by the 1,000 original; the 200 forecast is informational only.
        Assert.Null(await BudgetControlCheck.FindFirstViolationAsync(_fixture.DbContext, entry, CancellationToken.None));
    }

    [Fact]
    public async Task CreatingASecondRevision_OfTheSameOriginal_IsRefused()
    {
        var original = await CreateOriginalAsync();
        await VersionHandler().Handle(new CreateBudgetVersionCommand(original, BudgetVersion.Revised, "OPEX-2026-REV1", "Rev 1"), CancellationToken.None);

        var second = await VersionHandler().Handle(new CreateBudgetVersionCommand(original, BudgetVersion.Revised, "OPEX-2026-REV2", "Rev 2"), CancellationToken.None);

        Assert.Equal("Budget.AlreadyRevised", second.FirstError.Code);
        Assert.Contains("OPEX-2026-REV1", second.FirstError.Message);
    }

    [Fact]
    public async Task ASecondForecast_OfTheSameOriginal_IsFine()
    {
        var original = await CreateOriginalAsync();
        await VersionHandler().Handle(new CreateBudgetVersionCommand(original, BudgetVersion.Forecast, "OPEX-2026-FC1", "FC 1"), CancellationToken.None);

        var second = await VersionHandler().Handle(new CreateBudgetVersionCommand(original, BudgetVersion.Forecast, "OPEX-2026-FC2", "FC 2"), CancellationToken.None);

        Assert.True(second.IsSuccess);
    }

    [Fact]
    public async Task BuildingOnAForecast_OrOnAMissingBudget_OrWithADuplicateCode_IsRefused()
    {
        var original = await CreateOriginalAsync();
        var forecastId = (await VersionHandler().Handle(new CreateBudgetVersionCommand(original, BudgetVersion.Forecast, "OPEX-2026-FC1", "FC"), CancellationToken.None)).Value;

        var onForecast = await VersionHandler().Handle(new CreateBudgetVersionCommand(forecastId, BudgetVersion.Revised, "X", "X"), CancellationToken.None);
        Assert.Equal("Budget.ForecastIsNotABasis", onForecast.FirstError.Code);

        var missing = await VersionHandler().Handle(new CreateBudgetVersionCommand(Guid.NewGuid(), BudgetVersion.Revised, "X", "X"), CancellationToken.None);
        Assert.Equal("Budget.NotFound", missing.FirstError.Code);

        var dup = await VersionHandler().Handle(new CreateBudgetVersionCommand(original, BudgetVersion.Revised, "OPEX-2026", "X"), CancellationToken.None);
        Assert.Equal("Budget.CodeTaken", dup.FirstError.Code);

        var validator = new CreateBudgetVersionCommandValidator();
        Assert.False(validator.Validate(new CreateBudgetVersionCommand(Guid.NewGuid(), BudgetVersion.Original, "X", "X")).IsValid);
        Assert.True(validator.Validate(new CreateBudgetVersionCommand(Guid.NewGuid(), BudgetVersion.Revised, "X", "X")).IsValid);
    }

    [Fact]
    public async Task EditingAnOriginalsLines_ThroughTheHandlers_IsRefused()
    {
        var original = await CreateOriginalAsync();
        var lineId = await LineIdAsync(original);

        var setAmount = await SetAmountHandler().Handle(new SetBudgetLineAmountCommand(original, lineId, 5m), CancellationToken.None);
        Assert.Equal("Budget.LinesFixed", setAmount.FirstError.Code);

        var remove = await RemoveLineHandler().Handle(new RemoveBudgetLineCommand(original, lineId), CancellationToken.None);
        Assert.Equal("Budget.LinesFixed", remove.FirstError.Code);

        var addLine = await AddLineHandler().Handle(new AddBudgetLineCommand(original, _expenseId, null, _periodId, 1m), CancellationToken.None);
        // Blocked by the duplicate-line rule already in place, or by being fixed -- either way, nothing new is added.
        Assert.True(addLine.IsFailure);
        Assert.Equal(1, await _fixture.DbContext.BudgetLines.CountAsync(l => l.BudgetId == original));
    }

    [Fact]
    public async Task OnceARevisionExists_TheOriginalCannotBeChanged_AndNeitherCanTheRevisionAfterItIsSupersededByAnotherRevisionOfItself()
    {
        var original = await CreateOriginalAsync();
        var revisionId = (await VersionHandler().Handle(new CreateBudgetVersionCommand(original, BudgetVersion.Revised, "OPEX-2026-REV1", "Rev 1"), CancellationToken.None)).Value;

        // The original is both fixed (it's an Original) and superseded (a revision now exists); the handler
        // checks supersession first, since that is the more specific reason.
        var editOriginal = await SetAmountHandler().Handle(new SetBudgetLineAmountCommand(original, await LineIdAsync(original), 5m), CancellationToken.None);
        Assert.Equal("Budget.Superseded", editOriginal.FirstError.Code);

        // A revision can itself be revised; once that happens, editing the first revision is refused too.
        var secondRevisionId = (await VersionHandler().Handle(
            new CreateBudgetVersionCommand(revisionId, BudgetVersion.Revised, "OPEX-2026-REV2", "Rev 2"), CancellationToken.None)).Value;

        var editFirstRevision = await SetAmountHandler().Handle(new SetBudgetLineAmountCommand(revisionId, await LineIdAsync(revisionId), 5m), CancellationToken.None);
        Assert.Equal("Budget.Superseded", editFirstRevision.FirstError.Code);

        Assert.True((await SetAmountHandler().Handle(new SetBudgetLineAmountCommand(secondRevisionId, await LineIdAsync(secondRevisionId), 5m), CancellationToken.None)).IsSuccess);
    }

    [Fact]
    public async Task TheList_MarksEachBudgetsRoleClearly()
    {
        var original = await CreateOriginalAsync();
        var revisionId = (await VersionHandler().Handle(new CreateBudgetVersionCommand(original, BudgetVersion.Revised, "OPEX-2026-REV1", "Rev 1"), CancellationToken.None)).Value;
        var forecastId = (await VersionHandler().Handle(new CreateBudgetVersionCommand(revisionId, BudgetVersion.Forecast, "OPEX-2026-FC1", "FC 1"), CancellationToken.None)).Value;

        var list = (await new ListBudgetsQueryHandler(_fixture.DbContext).Handle(new ListBudgetsQuery(), CancellationToken.None)).Value;

        var originalDto = list.Single(b => b.Id == original);
        Assert.True(originalDto.IsSuperseded);
        Assert.False(originalDto.IsControlling);

        var revisionDto = list.Single(b => b.Id == revisionId);
        Assert.False(revisionDto.IsSuperseded);
        Assert.True(revisionDto.IsControlling);
        Assert.Equal(original, revisionDto.SourceBudgetId);

        var forecastDto = list.Single(b => b.Id == forecastId);
        Assert.False(forecastDto.IsControlling);
        Assert.Equal(revisionId, forecastDto.SourceBudgetId);
    }
}
