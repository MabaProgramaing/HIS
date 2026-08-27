using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class ClinicalNoteTemplateVersionTests
{
    [Fact]
    public void Create_SetsIsActiveTrue()
    {
        var version = ClinicalNoteTemplateVersion.Create(Guid.NewGuid(), 1, "[]", DateTimeOffset.UtcNow);

        Assert.True(version.IsActive);
        Assert.Equal(1, version.VersionNumber);
    }

    [Fact]
    public void Create_WithVersionNumberBelowOne_Throws()
    {
        Assert.Throws<ArgumentException>(() => ClinicalNoteTemplateVersion.Create(Guid.NewGuid(), 0, "[]", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Supersede_SetsIsActiveFalse()
    {
        var version = ClinicalNoteTemplateVersion.Create(Guid.NewGuid(), 1, "[]", DateTimeOffset.UtcNow);

        version.Supersede();

        Assert.False(version.IsActive);
    }
}
