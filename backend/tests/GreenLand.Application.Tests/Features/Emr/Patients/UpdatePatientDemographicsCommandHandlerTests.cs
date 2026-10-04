using GreenLand.Application.Features.Emr.Patients.Commands.UpdatePatientDemographics;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Patients;

public class UpdatePatientDemographicsCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;

    public UpdatePatientDemographicsCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();
        _patientId = patient.Id;
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_UpdatesDemographicsButNotMrn()
    {
        var handler = new UpdatePatientDemographicsCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var originalMrn = (await _fixture.DbContext.Patients.FindAsync(_patientId))!.Mrn;
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new UpdatePatientDemographicsCommand(
            _patientId, "Layla", "Haddad", null, BiologicalSex.Female, "Female", BloodType.OPositive,
            "0700000000", "layla@example.com", null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var patient = await _fixture.DbContext.Patients.FindAsync(_patientId);
        Assert.Equal("Layla", patient!.Name.FirstName);
        Assert.Equal(originalMrn, patient.Mrn);
        // No date of birth in the request leaves the stored one alone.
        Assert.Equal(new DateOnly(1990, 1, 1), patient.DateOfBirth);
    }

    [Fact]
    public async Task Handle_WithDateOfBirth_CorrectsIt()
    {
        var handler = new UpdatePatientDemographicsCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var command = new UpdatePatientDemographicsCommand(
            _patientId, "Amina", "Haddad", null, BiologicalSex.Female, null, BloodType.Unknown,
            null, null, null, null, null, new DateOnly(1991, 6, 15));

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        var patient = await _fixture.DbContext.Patients.FindAsync(_patientId);
        Assert.Equal(new DateOnly(1991, 6, 15), patient!.DateOfBirth);
    }

    [Fact]
    public void Validator_RejectsFutureDateOfBirth()
    {
        var command = new UpdatePatientDemographicsCommand(
            _patientId, "Amina", "Haddad", null, BiologicalSex.Female, null, BloodType.Unknown,
            null, null, null, null, null, DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(1)));

        var result = new UpdatePatientDemographicsCommandValidator().Validate(command);

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdatePatientDemographicsCommand.DateOfBirth));
    }

    [Fact]
    public async Task Handle_WithNationalIdTakenByAnotherPatient_FailsConflict()
    {
        var otherPatient = Patient.Create(
            PersonName.Create("Layla", "Salim"), new DateOnly(1988, 1, 1), BiologicalSex.Female, nationalId: "9988776655");
        _fixture.DbContext.Patients.Add(otherPatient);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new UpdatePatientDemographicsCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var command = new UpdatePatientDemographicsCommand(
            _patientId, "Amina", "Haddad", null, BiologicalSex.Female, null, BloodType.Unknown,
            null, null, null, null, "9988776655");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.NationalIdTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithUnknownPatient_FailsNotFound()
    {
        var handler = new UpdatePatientDemographicsCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var command = new UpdatePatientDemographicsCommand(
            Guid.NewGuid(), "Amina", "Haddad", null, BiologicalSex.Female, null, BloodType.Unknown,
            null, null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
