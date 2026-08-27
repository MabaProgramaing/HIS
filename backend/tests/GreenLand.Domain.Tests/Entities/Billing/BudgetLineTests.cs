using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class BudgetLineTests
{
    [Fact]
    public void AddLine_EmptyAccountId_Throws()
    {
        var budget = Budget.Create("BUD1", "IT Budget 2026", Guid.NewGuid());

        Assert.Throws<ArgumentException>(() => budget.AddLine(Guid.Empty, null, Guid.NewGuid(), 1000m));
    }

    [Fact]
    public void AddLine_EmptyFiscalPeriodId_Throws()
    {
        var budget = Budget.Create("BUD1", "IT Budget 2026", Guid.NewGuid());

        Assert.Throws<ArgumentException>(() => budget.AddLine(Guid.NewGuid(), null, Guid.Empty, 1000m));
    }

    [Fact]
    public void AddLine_NegativeBudgetedAmount_Throws()
    {
        var budget = Budget.Create("BUD1", "IT Budget 2026", Guid.NewGuid());

        Assert.Throws<ArgumentOutOfRangeException>(() => budget.AddLine(Guid.NewGuid(), null, Guid.NewGuid(), -1m));
    }
}
