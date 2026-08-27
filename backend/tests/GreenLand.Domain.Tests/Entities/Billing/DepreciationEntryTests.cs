using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class DepreciationEntryTests
{
    [Fact]
    public void Create_ValidEntry_SetsAllFields()
    {
        var fixedAssetId = Guid.NewGuid();
        var journalEntryId = Guid.NewGuid();
        var periodEndDate = new DateOnly(2026, 1, 31);

        var entry = DepreciationEntry.Create(fixedAssetId, periodEndDate, 1000m, journalEntryId);

        Assert.Equal(fixedAssetId, entry.FixedAssetId);
        Assert.Equal(periodEndDate, entry.PeriodEndDate);
        Assert.Equal(1000m, entry.Amount);
        Assert.Equal(journalEntryId, entry.JournalEntryId);
    }

    [Fact]
    public void Create_EmptyFixedAssetId_Throws() =>
        Assert.Throws<ArgumentException>(() => DepreciationEntry.Create(Guid.Empty, new DateOnly(2026, 1, 31), 1000m, Guid.NewGuid()));

    [Fact]
    public void Create_ZeroAmount_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => DepreciationEntry.Create(Guid.NewGuid(), new DateOnly(2026, 1, 31), 0m, Guid.NewGuid()));

    [Fact]
    public void Create_NegativeAmount_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => DepreciationEntry.Create(Guid.NewGuid(), new DateOnly(2026, 1, 31), -1m, Guid.NewGuid()));

    [Fact]
    public void Create_EmptyJournalEntryId_Throws() =>
        Assert.Throws<ArgumentException>(() => DepreciationEntry.Create(Guid.NewGuid(), new DateOnly(2026, 1, 31), 1000m, Guid.Empty));
}
