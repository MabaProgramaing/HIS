using GreenLand.Application.Features.Emr.Allergies.Commands.RecordAllergy;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Allergies;

public class RecordAllergyCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _recorderId;

    public RecordAllergyCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var recorder = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(recorder);
        _recorderId = recorder.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_RecordsAllergy()
    {
        var currentUser = new FakeCurrentUserService { UserId = _recorderId };
        var handler = new RecordAllergyCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeDateTimeProvider());

        var command = new RecordAllergyCommand(
            _patientId, AllergyCategory.Medication, "Penicillin", "Hives", AllergySeverity.Severe, AllergyCriticality.High,
            AllergyVerificationStatus.Confirmed, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var allergy = await _fixture.DbContext.Allergies.FindAsync(result.Value);
        Assert.NotNull(allergy);
        Assert.Equal(AllergyStatus.Active, allergy!.Status);
        Assert.Equal(_recorderId, allergy.RecordedBy);
    }

    [Fact]
    public async Task Handle_WithUnknownPatient_FailsNotFound()
    {
        var currentUser = new FakeCurrentUserService { UserId = _recorderId };
        var handler = new RecordAllergyCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeDateTimeProvider());

        var command = new RecordAllergyCommand(
            Guid.NewGuid(), AllergyCategory.Medication, "Penicillin", "Hives", AllergySeverity.Severe, AllergyCriticality.High,
            AllergyVerificationStatus.Confirmed, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithoutAuthenticatedUser_FailsUnauthorized()
    {
        var currentUser = new FakeCurrentUserService { UserId = null };
        var handler = new RecordAllergyCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeDateTimeProvider());

        var command = new RecordAllergyCommand(
            _patientId, AllergyCategory.Medication, "Penicillin", "Hives", AllergySeverity.Severe, AllergyCriticality.High,
            AllergyVerificationStatus.Confirmed, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Auth.Unauthenticated", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
