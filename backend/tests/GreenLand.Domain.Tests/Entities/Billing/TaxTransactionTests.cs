using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class TaxTransactionTests
{
    [Fact]
    public void Create_ValidTransaction_ComputesTaxAmountFromRate()
    {
        var taxCodeId = Guid.NewGuid();
        var fiscalPeriodId = Guid.NewGuid();
        var journalEntryId = Guid.NewGuid();
        var taxAccountId = Guid.NewGuid();

        var transaction = TaxTransaction.Create(
            taxCodeId, TaxDirection.Output, new DateOnly(2026, 1, 15), 1000m, 15m, fiscalPeriodId, journalEntryId, taxAccountId, " Sale to Acme ");

        Assert.Equal(taxCodeId, transaction.TaxCodeId);
        Assert.Equal(TaxDirection.Output, transaction.Direction);
        Assert.Equal(new DateOnly(2026, 1, 15), transaction.TransactionDate);
        Assert.Equal(1000m, transaction.TaxableAmount);
        Assert.Equal(15m, transaction.RateApplied);
        Assert.Equal(150m, transaction.TaxAmount);
        Assert.Equal(fiscalPeriodId, transaction.FiscalPeriodId);
        Assert.Equal(journalEntryId, transaction.JournalEntryId);
        Assert.Equal(taxAccountId, transaction.TaxAccountId);
        Assert.Equal("Sale to Acme", transaction.Description);
    }

    [Fact]
    public void Create_EmptyTaxAccountId_Throws() =>
        Assert.Throws<ArgumentException>(() => TaxTransaction.Create(
            Guid.NewGuid(), TaxDirection.Output, new DateOnly(2026, 1, 15), 1000m, 15m, Guid.NewGuid(), Guid.NewGuid(), Guid.Empty));

    [Fact]
    public void Create_EmptyTaxCodeId_Throws() =>
        Assert.Throws<ArgumentException>(() => TaxTransaction.Create(
            Guid.Empty, TaxDirection.Output, new DateOnly(2026, 1, 15), 1000m, 15m, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));

    [Fact]
    public void Create_ZeroTaxableAmount_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TaxTransaction.Create(
            Guid.NewGuid(), TaxDirection.Output, new DateOnly(2026, 1, 15), 0m, 15m, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));

    [Fact]
    public void Create_NegativeRate_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TaxTransaction.Create(
            Guid.NewGuid(), TaxDirection.Output, new DateOnly(2026, 1, 15), 1000m, -1m, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));

    [Fact]
    public void Create_ZeroRate_ThrowsBecauseComputedTaxAmountIsZero() =>
        Assert.Throws<ArgumentException>(() => TaxTransaction.Create(
            Guid.NewGuid(), TaxDirection.Output, new DateOnly(2026, 1, 15), 1000m, 0m, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));

    [Fact]
    public void Create_EmptyFiscalPeriodId_Throws() =>
        Assert.Throws<ArgumentException>(() => TaxTransaction.Create(
            Guid.NewGuid(), TaxDirection.Output, new DateOnly(2026, 1, 15), 1000m, 15m, Guid.Empty, Guid.NewGuid(), Guid.NewGuid()));

    [Fact]
    public void Create_EmptyJournalEntryId_Throws() =>
        Assert.Throws<ArgumentException>(() => TaxTransaction.Create(
            Guid.NewGuid(), TaxDirection.Output, new DateOnly(2026, 1, 15), 1000m, 15m, Guid.NewGuid(), Guid.Empty, Guid.NewGuid()));
}
