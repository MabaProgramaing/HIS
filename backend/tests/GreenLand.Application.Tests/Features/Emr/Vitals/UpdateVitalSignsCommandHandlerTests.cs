using GreenLand.Application.Features.Emr.Vitals.Commands.UpdateVitalSigns;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using VitalSignsEntity = GreenLand.Domain.Entities.Emr.VitalSigns;

namespace GreenLand.Application.Tests.Features.Emr.Vitals;

public class UpdateVitalSignsCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _vitalSignsId;

    public UpdateVitalSignsCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);

        var recorder = AppUser.Create("nurse.lina", "hash", PersonName.Create("Lina", "Saad"), ContactInfo.Create("lina@example.com"));
        _fixture.DbContext.AppUsers.Add(recorder);

        var vitalSigns = VitalSignsEntity.Create(patient.Id, encounter.Id, recorder.Id, DateTimeOffset.UtcNow, heartRate: 72);
        _fixture.DbContext.VitalSigns.Add(vitalSigns);
        _vitalSignsId = vitalSigns.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_UpdatesReading()
    {
        var handler = new UpdateVitalSignsCommandHandler(_fixture.UnitOfWork);

        var command = new UpdateVitalSignsCommand(_vitalSignsId, 38.0m, null, null, 95, null, null, null, null, 5, null, null, "Post-exercise");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var vitalSigns = await _fixture.DbContext.VitalSigns.FindAsync(_vitalSignsId);
        Assert.Equal(95, vitalSigns!.HeartRate);
        Assert.Equal(38.0m, vitalSigns.TemperatureCelsius);
    }

    [Fact]
    public async Task Handle_WithUnknownVitalSigns_FailsNotFound()
    {
        var handler = new UpdateVitalSignsCommandHandler(_fixture.UnitOfWork);

        var command = new UpdateVitalSignsCommand(Guid.NewGuid(), null, null, null, null, null, null, null, null, null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("VitalSigns.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
