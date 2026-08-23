using GreenLand.Application.Features.Emr.ClinicalNotes.Commands.CreateClinicalNoteDraft;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.ClinicalNotes;

public class CreateClinicalNoteDraftCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _encounterId;
    private readonly Guid _authorId;

    public CreateClinicalNoteDraftCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var encounter = Encounter.Create(_patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _encounterId = encounter.Id;

        var author = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(author);
        _authorId = author.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_CreatesDraftNote()
    {
        var currentUser = new FakeCurrentUserService { UserId = _authorId };
        var handler = new CreateClinicalNoteDraftCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeDateTimeProvider());

        var command = new CreateClinicalNoteDraftCommand(
            _patientId, _encounterId, ClinicalNoteType.ProgressNote, "Progress Note", "Patient stable.", null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var note = await _fixture.DbContext.ClinicalNotes.FindAsync(result.Value);
        Assert.NotNull(note);
        Assert.Equal(ClinicalNoteStatus.Draft, note!.Status);
    }

    [Fact]
    public async Task Handle_WithEncounterBelongingToDifferentPatient_FailsValidation()
    {
        var otherPatient = Patient.Create(PersonName.Create("Layla", "Salim"), new DateOnly(1988, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(otherPatient);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var currentUser = new FakeCurrentUserService { UserId = Guid.NewGuid() };
        var handler = new CreateClinicalNoteDraftCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeDateTimeProvider());

        var command = new CreateClinicalNoteDraftCommand(
            otherPatient.Id, _encounterId, ClinicalNoteType.ProgressNote, "Progress Note", "Patient stable.", null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ClinicalNote.EncounterPatientMismatch", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithoutAuthenticatedUser_FailsUnauthorized()
    {
        var currentUser = new FakeCurrentUserService { UserId = null };
        var handler = new CreateClinicalNoteDraftCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeDateTimeProvider());

        var command = new CreateClinicalNoteDraftCommand(
            _patientId, _encounterId, ClinicalNoteType.ProgressNote, "Progress Note", "Patient stable.", null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Auth.Unauthenticated", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
