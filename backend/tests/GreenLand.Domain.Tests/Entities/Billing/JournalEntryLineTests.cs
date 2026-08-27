using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class JournalEntryLineTests
{
    [Fact]
    public void Create_WithBothDebitAndCreditNonZero_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            JournalEntryLine.Create(Guid.NewGuid(), 100m, 50m, "USD", 1m, 100m, 50m));
    }

    [Fact]
    public void Create_WithBothDebitAndCreditZero_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            JournalEntryLine.Create(Guid.NewGuid(), 0m, 0m, "USD", 1m, 0m, 0m));
    }

    [Fact]
    public void Create_WithMismatchedBaseCurrencySide_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            JournalEntryLine.Create(Guid.NewGuid(), 100m, 0m, "USD", 1m, baseCurrencyDebitAmount: 0m, baseCurrencyCreditAmount: 100m));
    }

    [Fact]
    public void Create_WithZeroExchangeRate_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            JournalEntryLine.Create(Guid.NewGuid(), 100m, 0m, "USD", 0m, 100m, 0m));
    }

    [Fact]
    public void Create_ValidDebitLine_Succeeds()
    {
        var line = JournalEntryLine.Create(Guid.NewGuid(), 100m, 0m, "usd", 1m, 100m, 0m);

        Assert.Equal(100m, line.DebitAmount);
        Assert.Equal(0m, line.CreditAmount);
        Assert.Equal("USD", line.CurrencyCode);
    }

    [Fact]
    public void Create_WithoutDimensions_LeavesThemNull()
    {
        var line = JournalEntryLine.Create(Guid.NewGuid(), 100m, 0m, "USD", 1m, 100m, 0m);

        Assert.Null(line.CostCenterId);
        Assert.Null(line.ProfitCenterId);
    }

    [Fact]
    public void Create_WithDimensions_StoresThem()
    {
        var costCenterId = Guid.NewGuid();
        var profitCenterId = Guid.NewGuid();

        var line = JournalEntryLine.Create(
            Guid.NewGuid(), 100m, 0m, "USD", 1m, 100m, 0m,
            description: null, costCenterId: costCenterId, profitCenterId: profitCenterId);

        Assert.Equal(costCenterId, line.CostCenterId);
        Assert.Equal(profitCenterId, line.ProfitCenterId);
    }
}
