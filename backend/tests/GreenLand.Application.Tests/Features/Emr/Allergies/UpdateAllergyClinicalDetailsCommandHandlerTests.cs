using GreenLand.Application.Features.Emr.Allergies.Commands.UpdateAllergyClinicalDetails;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Allergies;

public class UpdateAllergyClinicalDetailsCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _allergyId;

    public UpdateAllergyClinicalDetailsCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var recorder = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(recorder);

        var allergy = Allergy.Create(
            patient.Id, AllergyCategory.Medication, "Penicillin", "Hives", AllergySeverity.Mild, AllergyCriticality.Low,
            AllergyVerificationStatus.Unconfirmed, recorder.Id, DateTimeOffset.UtcNow);
        _fixture.DbContext.Allergies.Add(allergy);
        _allergyId = allergy.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_UpdatesClinicalDetails()
    {
        var handler = new UpdateAllergyClinicalDetailsCommandHandler(_fixture.UnitOfWork);

        var command = new UpdateAllergyClinicalDetailsCommand(
            _allergyId, "Hives and swelling", AllergySeverity.Severe, AllergyCriticality.High, AllergyVerificationStatus.Confirmed, "Confirmed via challenge test");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var allergy = await _fixture.DbContext.Allergies.FindAsync(_allergyId);
        Assert.Equal(AllergySeverity.Severe, allergy!.Severity);
        Assert.Equal(AllergyCriticality.High, allergy.Criticality);
    }

    [Fact]
    public async Task Handle_WithUnknownAllergy_FailsNotFound()
    {
        var handler = new UpdateAllergyClinicalDetailsCommandHandler(_fixture.UnitOfWork);

        var command = new UpdateAllergyClinicalDetailsCommand(
            Guid.NewGuid(), "Hives", AllergySeverity.Mild, AllergyCriticality.Low, AllergyVerificationStatus.Unconfirmed, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Allergy.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
