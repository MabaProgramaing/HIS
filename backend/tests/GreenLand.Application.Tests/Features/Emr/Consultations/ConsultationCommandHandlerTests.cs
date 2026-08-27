using GreenLand.Application.Features.Emr.Consultations.Commands.AcceptConsultation;
using GreenLand.Application.Features.Emr.Consultations.Commands.CancelConsultation;
using GreenLand.Application.Features.Emr.Consultations.Commands.CompleteConsultation;
using GreenLand.Application.Features.Emr.Consultations.Commands.DeclineConsultation;
using GreenLand.Application.Features.Emr.Consultations.Commands.RequestConsultation;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Consultations;

public class ConsultationCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _encounterId;
    private readonly Guid _providerId;

    public ConsultationCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var encounter = Encounter.Create(patient.Id, EncounterType.Inpatient, "Sepsis workup", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _encounterId = encounter.Id;

        var provider = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Khalil"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(provider);
        _providerId = provider.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private RequestConsultationCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = _providerId }, new FakeDateTimeProvider());

    private async Task<Guid> RequestConsultationAsync()
    {
        var result = await CreateHandler().Handle(
            new RequestConsultationCommand(
                _patientId, _encounterId, "Infectious Disease", "Recommend antibiotic regimen", OrderPriority.Urgent, null),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    [Fact]
    public async Task Request_WithValidRequest_CreatesConsultation()
    {
        var consultationId = await RequestConsultationAsync();

        var consultation = await _fixture.DbContext.Consultations.FindAsync(consultationId);
        Assert.NotNull(consultation);
        Assert.Equal(ConsultationStatus.Requested, consultation!.Status);
        Assert.Equal(_providerId, consultation.RequestingProviderId);
    }

    [Fact]
    public async Task Request_WithUnknownEncounter_FailsValidation()
    {
        var handler = CreateHandler();

        var result = await handler.Handle(
            new RequestConsultationCommand(_patientId, Guid.NewGuid(), "Infectious Disease", "Question", OrderPriority.Urgent, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Consultation.InvalidEncounter", result.FirstError.Code);
    }

    [Fact]
    public async Task Accept_ThenComplete_Succeeds()
    {
        var consultationId = await RequestConsultationAsync();

        var acceptHandler = new AcceptConsultationCommandHandler(_fixture.UnitOfWork);
        await acceptHandler.Handle(new AcceptConsultationCommand(consultationId, _providerId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var completeHandler = new CompleteConsultationCommandHandler(_fixture.UnitOfWork, new FakeDateTimeProvider());
        var result = await completeHandler.Handle(
            new CompleteConsultationCommand(consultationId, "Switch to meropenem", "Reassess in 48h", "ID follow-up in 1 week"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        var consultation = await _fixture.DbContext.Consultations.FindAsync(consultationId);
        Assert.Equal(ConsultationStatus.Completed, consultation!.Status);
        Assert.Equal("Switch to meropenem", consultation.Response);
        Assert.NotNull(consultation.RespondedAt);
    }

    [Fact]
    public async Task Decline_SetsStatusDeclined()
    {
        var consultationId = await RequestConsultationAsync();

        var handler = new DeclineConsultationCommandHandler(_fixture.UnitOfWork);
        var result = await handler.Handle(new DeclineConsultationCommand(consultationId, "Not covering consults today"), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var consultation = await _fixture.DbContext.Consultations.FindAsync(consultationId);
        Assert.Equal(ConsultationStatus.Declined, consultation!.Status);
    }

    [Fact]
    public async Task Cancel_AfterCompleted_FailsConflict()
    {
        var consultationId = await RequestConsultationAsync();

        var completeHandler = new CompleteConsultationCommandHandler(_fixture.UnitOfWork, new FakeDateTimeProvider());
        await completeHandler.Handle(new CompleteConsultationCommand(consultationId, "Answered", null, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var cancelHandler = new CancelConsultationCommandHandler(_fixture.UnitOfWork);
        var result = await cancelHandler.Handle(new CancelConsultationCommand(consultationId, "too late"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Consultation.InvalidStatus", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
