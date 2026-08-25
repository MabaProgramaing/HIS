using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class GrievanceInvestigationNoteTests
{
    [Fact]
    public void Create_Valid_SetsFields()
    {
        var grievanceId = Guid.NewGuid();
        var recordedAt = DateTimeOffset.UtcNow;

        var note = GrievanceInvestigationNote.Create(grievanceId, "Interviewed the complainant", "Investigator A", recordedAt);

        Assert.Equal(grievanceId, note.GrievanceId);
        Assert.Equal("Interviewed the complainant", note.Note);
        Assert.Equal(recordedAt, note.RecordedAt);
    }

    [Fact]
    public void Create_WithEmptyNote_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            GrievanceInvestigationNote.Create(Guid.NewGuid(), " ", "Investigator A", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Create_WithEmptyGrievanceId_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            GrievanceInvestigationNote.Create(Guid.Empty, "Note", "Investigator A", DateTimeOffset.UtcNow));
    }
}
