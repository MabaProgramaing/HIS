using GreenLand.Application.Features.Emr.ClinicalNotes.Commands.AmendClinicalNote;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.ClinicalNotes;

public class AmendClinicalNoteCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _signedNoteId;
    private readonly Guid _draftNoteId;
    private readonly Guid _clinicianId;

    public AmendClinicalNoteCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);

        var clinician = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(clinician);
        _clinicianId = clinician.Id;

        var signedNote = ClinicalNote.Create(
            patient.Id, encounter.Id, ClinicalNoteType.ProgressNote, "Progress Note", "Patient stable.", clinician.Id, DateTimeOffset.UtcNow);
        signedNote.Complete();
        signedNote.Sign(clinician.Id, DateTimeOffset.UtcNow);
        _fixture.DbContext.ClinicalNotes.Add(signedNote);
        _signedNoteId = signedNote.Id;

        var draftNote = ClinicalNote.Create(
            patient.Id, encounter.Id, ClinicalNoteType.ProgressNote, "Draft Note", "In progress.", clinician.Id, DateTimeOffset.UtcNow);
        _fixture.DbContext.ClinicalNotes.Add(draftNote);
        _draftNoteId = draftNote.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_OnSignedNote_CreatesAmendmentAndSetsStatusAmended()
    {
        var currentUser = new FakeCurrentUserService { UserId = _clinicianId };
        var handler = new AmendClinicalNoteCommandHandler(_fixture.UnitOfWork, currentUser, new FakeDateTimeProvider());

        var command = new AmendClinicalNoteCommand(_signedNoteId, ClinicalNoteAmendmentType.Addendum, "Adding follow-up plan.", "Omitted from original note.");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var note = await _fixture.DbContext.ClinicalNotes.FindAsync(_signedNoteId);
        Assert.Equal(ClinicalNoteStatus.Amended, note!.Status);

        var amendment = await _fixture.DbContext.ClinicalNoteAmendments.FindAsync(result.Value);
        Assert.NotNull(amendment);
        Assert.Equal("Adding follow-up plan.", amendment!.AmendedText);
    }

    [Fact]
    public async Task Handle_OnDraftNote_FailsConflict()
    {
        var currentUser = new FakeCurrentUserService { UserId = Guid.NewGuid() };
        var handler = new AmendClinicalNoteCommandHandler(_fixture.UnitOfWork, currentUser, new FakeDateTimeProvider());

        var command = new AmendClinicalNoteCommand(_draftNoteId, ClinicalNoteAmendmentType.Addendum, "Adding note.", "Reason.");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ClinicalNote.InvalidStatus", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
