using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class RevaluationEntryTests
{
    [Fact]
    public void Create_PositiveAmount_SetsAllFields()
    {
        var fixedAssetId = Guid.NewGuid();
        var journalEntryId = Guid.NewGuid();
        var revaluationDate = new DateOnly(2026, 6, 30);

        var entry = RevaluationEntry.Create(fixedAssetId, revaluationDate, 1500m, journalEntryId);

        Assert.Equal(fixedAssetId, entry.FixedAssetId);
        Assert.Equal(revaluationDate, entry.RevaluationDate);
        Assert.Equal(1500m, entry.Amount);
        Assert.Equal(journalEntryId, entry.JournalEntryId);
    }

    [Fact]
    public void Create_NegativeAmount_Allowed()
    {
        var entry = RevaluationEntry.Create(Guid.NewGuid(), new DateOnly(2026, 6, 30), -1500m, Guid.NewGuid());

        Assert.Equal(-1500m, entry.Amount);
    }

    [Fact]
    public void Create_EmptyFixedAssetId_Throws() =>
        Assert.Throws<ArgumentException>(() => RevaluationEntry.Create(Guid.Empty, new DateOnly(2026, 6, 30), 1500m, Guid.NewGuid()));

    [Fact]
    public void Create_ZeroAmount_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => RevaluationEntry.Create(Guid.NewGuid(), new DateOnly(2026, 6, 30), 0m, Guid.NewGuid()));

    [Fact]
    public void Create_EmptyJournalEntryId_Throws() =>
        Assert.Throws<ArgumentException>(() => RevaluationEntry.Create(Guid.NewGuid(), new DateOnly(2026, 6, 30), 1500m, Guid.Empty));
}
