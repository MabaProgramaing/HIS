using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class ClinicalNoteTests
{
    private static ClinicalNote CreateDraft() => ClinicalNote.Create(
        Guid.NewGuid(), Guid.NewGuid(), ClinicalNoteType.ProgressNote, "Progress Note", "Patient doing well.",
        Guid.NewGuid(), DateTimeOffset.UtcNow);

    [Fact]
    public void Create_SetsStatusDraft()
    {
        var note = CreateDraft();

        Assert.Equal(ClinicalNoteStatus.Draft, note.Status);
    }

    [Fact]
    public void UpdateDraftContent_WhileDraft_Succeeds()
    {
        var note = CreateDraft();

        note.UpdateDraftContent("Updated Title", "Updated text.", null);

        Assert.Equal("Updated Title", note.Title);
        Assert.Equal("Updated text.", note.NoteText);
    }

    [Fact]
    public void UpdateDraftContent_AfterSigning_Throws()
    {
        var note = CreateDraft();
        note.Complete();
        note.Sign(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => note.UpdateDraftContent("New Title", "New text.", null));
    }

    [Fact]
    public void Sign_BeforeCompleting_Throws()
    {
        var note = CreateDraft();

        Assert.Throws<InvalidOperationException>(() => note.Sign(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Sign_AfterCompleting_SetsStatusSignedAndRaisesEvent()
    {
        var note = CreateDraft();
        note.Complete();
        note.ClearDomainEvents();

        var signedBy = Guid.NewGuid();
        var signedAt = DateTimeOffset.UtcNow;
        note.Sign(signedBy, signedAt);

        Assert.Equal(ClinicalNoteStatus.Signed, note.Status);
        Assert.Equal(signedBy, note.SignedBy);
        Assert.Equal(signedAt, note.SignedAt);
        Assert.Single(note.DomainEvents);
    }

    [Fact]
    public void Sign_Twice_ThrowsOnSecondCall()
    {
        var note = CreateDraft();
        note.Complete();
        note.Sign(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => note.Sign(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Cosign_BeforeSigning_Throws()
    {
        var note = CreateDraft();

        Assert.Throws<InvalidOperationException>(() => note.Cosign(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Cosign_AfterSigning_SetsStatusCosigned()
    {
        var note = CreateDraft();
        note.Complete();
        note.Sign(Guid.NewGuid(), DateTimeOffset.UtcNow);

        var cosignedBy = Guid.NewGuid();
        note.Cosign(cosignedBy, DateTimeOffset.UtcNow);

        Assert.Equal(ClinicalNoteStatus.Cosigned, note.Status);
        Assert.Equal(cosignedBy, note.CosignedBy);
    }

    [Fact]
    public void Amend_BeforeSigning_Throws()
    {
        var note = CreateDraft();

        Assert.Throws<InvalidOperationException>(() => note.Amend(ClinicalNoteAmendmentType.Addendum));
    }

    [Fact]
    public void Amend_WithAddendum_SetsStatusAmended()
    {
        var note = CreateDraft();
        note.Complete();
        note.Sign(Guid.NewGuid(), DateTimeOffset.UtcNow);
        note.ClearDomainEvents();

        note.Amend(ClinicalNoteAmendmentType.Addendum);

        Assert.Equal(ClinicalNoteStatus.Amended, note.Status);
        Assert.Single(note.DomainEvents);
    }

    [Fact]
    public void Amend_WithCorrection_SetsStatusCorrected()
    {
        var note = CreateDraft();
        note.Complete();
        note.Sign(Guid.NewGuid(), DateTimeOffset.UtcNow);

        note.Amend(ClinicalNoteAmendmentType.Correction);

        Assert.Equal(ClinicalNoteStatus.Corrected, note.Status);
    }

    [Fact]
    public void MarkEnteredInError_FromAnyStatus_SetsStatusAndReason()
    {
        var note = CreateDraft();

        note.MarkEnteredInError("Wrong patient chart.");

        Assert.Equal(ClinicalNoteStatus.EnteredInError, note.Status);
        Assert.Equal("Wrong patient chart.", note.EnteredInErrorReason);
    }

    [Fact]
    public void MarkEnteredInError_WithEmptyReason_Throws()
    {
        var note = CreateDraft();

        Assert.Throws<ArgumentException>(() => note.MarkEnteredInError(""));
    }
}
