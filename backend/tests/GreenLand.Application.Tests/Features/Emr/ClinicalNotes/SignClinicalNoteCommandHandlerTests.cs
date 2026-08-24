using GreenLand.Application.Features.Emr.ClinicalNotes.Commands.SignClinicalNote;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.ClinicalNotes;

public class SignClinicalNoteCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _noteId;
    private readonly Guid _signerId;

    public SignClinicalNoteCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);

        var author = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(author);
        _signerId = author.Id;

        var note = ClinicalNote.Create(
            patient.Id, encounter.Id, ClinicalNoteType.ProgressNote, "Progress Note", "Patient stable.", author.Id, DateTimeOffset.UtcNow);
        note.Complete();
        _fixture.DbContext.ClinicalNotes.Add(note);
        _noteId = note.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithCompletedNote_SignsIt()
    {
        var currentUser = new FakeCurrentUserService { UserId = _signerId };
        var handler = new SignClinicalNoteCommandHandler(_fixture.UnitOfWork, currentUser, new FakeDateTimeProvider());

        var result = await handler.Handle(new SignClinicalNoteCommand(_noteId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var note = await _fixture.DbContext.ClinicalNotes.FindAsync(_noteId);
        Assert.Equal(ClinicalNoteStatus.Signed, note!.Status);
    }

    [Fact]
    public async Task Handle_CalledTwice_SecondCallFailsConflict()
    {
        var currentUser = new FakeCurrentUserService { UserId = _signerId };
        var handler = new SignClinicalNoteCommandHandler(_fixture.UnitOfWork, currentUser, new FakeDateTimeProvider());

        await handler.Handle(new SignClinicalNoteCommand(_noteId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await handler.Handle(new SignClinicalNoteCommand(_noteId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ClinicalNote.InvalidStatus", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithUnknownNote_FailsNotFound()
    {
        var currentUser = new FakeCurrentUserService { UserId = Guid.NewGuid() };
        var handler = new SignClinicalNoteCommandHandler(_fixture.UnitOfWork, currentUser, new FakeDateTimeProvider());

        var result = await handler.Handle(new SignClinicalNoteCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ClinicalNote.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
