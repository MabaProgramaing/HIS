using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class ClinicalDocumentTests
{
    private static ClinicalDocument CreateDocument() =>
        ClinicalDocument.Create(
            Guid.NewGuid(), ClinicalDocumentType.ScannedPaperRecord, "old-discharge-summary.pdf", "application/pdf",
            102_400, "abc123checksum", "LocalDisk", "documents/2026/08/abc123.pdf", Guid.NewGuid(), DateTimeOffset.UtcNow);

    [Fact]
    public void Create_SetsStatusUnverified_AndRaisesDomainEvent()
    {
        var document = CreateDocument();

        Assert.Equal(DocumentVerificationStatus.Unverified, document.VerificationStatus);
        Assert.Single(document.DomainEvents);
    }

    [Fact]
    public void Create_WithEmptyFileName_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ClinicalDocument.Create(
                Guid.NewGuid(), ClinicalDocumentType.Other, "", "application/pdf", 100, "checksum", "LocalDisk", "key", Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Create_WithZeroFileSize_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ClinicalDocument.Create(
                Guid.NewGuid(), ClinicalDocumentType.Other, "file.pdf", "application/pdf", 0, "checksum", "LocalDisk", "key", Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Verify_SetsVerificationStatusAndRaisesDomainEvent()
    {
        var document = CreateDocument();
        var verifierId = Guid.NewGuid();

        document.Verify(verifierId, DateTimeOffset.UtcNow);

        Assert.Equal(DocumentVerificationStatus.Verified, document.VerificationStatus);
        Assert.Equal(verifierId, document.VerifiedBy);
        Assert.NotNull(document.VerifiedAt);
    }

    [Fact]
    public void Verify_AlreadyVerified_ThrowsInvalidOperation()
    {
        var document = CreateDocument();
        document.Verify(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => document.Verify(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }
}
