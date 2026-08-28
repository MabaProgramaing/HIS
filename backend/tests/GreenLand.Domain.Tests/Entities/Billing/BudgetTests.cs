using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class BudgetTests
{
    private static Budget CreateBudget() => Budget.Create("BUD1", "IT Budget 2026", Guid.NewGuid());

    [Fact]
    public void Create_ValidBudget_SetsAllFieldsAndDefaultsToOriginalVersion()
    {
        var fiscalYearId = Guid.NewGuid();

        var budget = Budget.Create("bud1", " IT Budget 2026 ", fiscalYearId);

        Assert.Equal("BUD1", budget.Code);
        Assert.Equal("IT Budget 2026", budget.Name);
        Assert.Equal(fiscalYearId, budget.FiscalYearId);
        Assert.Equal(BudgetVersion.Original, budget.Version);
        Assert.Empty(budget.Lines);
    }

    [Fact]
    public void Create_EmptyCode_Throws() =>
        Assert.Throws<ArgumentException>(() => Budget.Create("", "IT Budget 2026", Guid.NewGuid()));

    [Fact]
    public void Create_EmptyName_Throws() =>
        Assert.Throws<ArgumentException>(() => Budget.Create("BUD1", "", Guid.NewGuid()));

    [Fact]
    public void Create_EmptyFiscalYearId_Throws() =>
        Assert.Throws<ArgumentException>(() => Budget.Create("BUD1", "IT Budget 2026", Guid.Empty));

    [Fact]
    public void AddLine_ValidLine_AppendsToLinesAndAssignsBudgetId()
    {
        var budget = CreateBudget();
        var accountId = Guid.NewGuid();
        var fiscalPeriodId = Guid.NewGuid();

        var line = budget.AddLine(accountId, null, fiscalPeriodId, 1000m);

        Assert.Single(budget.Lines);
        Assert.Equal(budget.Id, line.BudgetId);
        Assert.Equal(accountId, line.AccountId);
        Assert.Null(line.CostCenterId);
        Assert.Equal(fiscalPeriodId, line.FiscalPeriodId);
        Assert.Equal(1000m, line.BudgetedAmount);
    }

    [Fact]
    public void AddLine_WithCostCenter_SetsCostCenterId()
    {
        var budget = CreateBudget();
        var costCenterId = Guid.NewGuid();

        var line = budget.AddLine(Guid.NewGuid(), costCenterId, Guid.NewGuid(), 500m);

        Assert.Equal(costCenterId, line.CostCenterId);
    }

    [Fact]
    public void AddLine_ZeroBudgetedAmount_Throws()
    {
        var budget = CreateBudget();

        Assert.Throws<ArgumentOutOfRangeException>(() => budget.AddLine(Guid.NewGuid(), null, Guid.NewGuid(), 0m));
    }

    [Fact]
    public void AddLine_MultipleLines_AllAppearInLines()
    {
        var budget = CreateBudget();

        budget.AddLine(Guid.NewGuid(), null, Guid.NewGuid(), 1000m);
        budget.AddLine(Guid.NewGuid(), null, Guid.NewGuid(), 2000m);

        Assert.Equal(2, budget.Lines.Count);
    }
}
