using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class AssetImpairmentTests
{
    [Fact]
    public void Create_ValidImpairment_SetsAllFields()
    {
        var fixedAssetId = Guid.NewGuid();
        var journalEntryId = Guid.NewGuid();
        var impairmentDate = new DateOnly(2026, 6, 30);

        var impairment = AssetImpairment.Create(fixedAssetId, impairmentDate, 1500m, journalEntryId);

        Assert.Equal(fixedAssetId, impairment.FixedAssetId);
        Assert.Equal(impairmentDate, impairment.ImpairmentDate);
        Assert.Equal(1500m, impairment.Amount);
        Assert.Equal(journalEntryId, impairment.JournalEntryId);
    }

    [Fact]
    public void Create_EmptyFixedAssetId_Throws() =>
        Assert.Throws<ArgumentException>(() => AssetImpairment.Create(Guid.Empty, new DateOnly(2026, 6, 30), 1500m, Guid.NewGuid()));

    [Fact]
    public void Create_ZeroAmount_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => AssetImpairment.Create(Guid.NewGuid(), new DateOnly(2026, 6, 30), 0m, Guid.NewGuid()));

    [Fact]
    public void Create_NegativeAmount_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => AssetImpairment.Create(Guid.NewGuid(), new DateOnly(2026, 6, 30), -100m, Guid.NewGuid()));

    [Fact]
    public void Create_EmptyJournalEntryId_Throws() =>
        Assert.Throws<ArgumentException>(() => AssetImpairment.Create(Guid.NewGuid(), new DateOnly(2026, 6, 30), 1500m, Guid.Empty));
}
