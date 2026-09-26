using GreenLand.Application.Features.Emr.MedicationOrders.Commands.PrescribeMedication;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.MedicationOrders;

public class PrescribeMedicationCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _encounterId;
    private readonly Guid _prescriberId;

    public PrescribeMedicationCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var encounter = Encounter.Create(_patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _encounterId = encounter.Id;

        var prescriber = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(prescriber);
        _prescriberId = prescriber.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_PrescribesMedication()
    {
        var currentUser = new FakeCurrentUserService { UserId = _prescriberId };
        var handler = new PrescribeMedicationCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeCurrentEmployeeResolver(), new FakePhysicianClinicalStatusProvider());

        var command = new PrescribeMedicationCommand(
            _patientId, _encounterId, "Amoxicillin", "500mg", MedicationRoute.Oral, "Three times daily", new DateOnly(2026, 1, 1),
            MedicationSource.Outpatient, null, null, null, null, null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var order = await _fixture.DbContext.MedicationOrders.FindAsync(result.Value);
        Assert.NotNull(order);
        Assert.Equal(MedicationOrderStatus.Active, order!.Status);
        Assert.Equal(_prescriberId, order.PrescriberId);
    }

    [Fact]
    public async Task Handle_WithEncounterBelongingToDifferentPatient_FailsValidation()
    {
        var otherPatient = Patient.Create(PersonName.Create("Layla", "Salim"), new DateOnly(1988, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(otherPatient);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var currentUser = new FakeCurrentUserService { UserId = _prescriberId };
        var handler = new PrescribeMedicationCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeCurrentEmployeeResolver(), new FakePhysicianClinicalStatusProvider());

        var command = new PrescribeMedicationCommand(
            otherPatient.Id, _encounterId, "Amoxicillin", "500mg", MedicationRoute.Oral, "Three times daily", new DateOnly(2026, 1, 1),
            MedicationSource.Outpatient, null, null, null, null, null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("MedicationOrder.InvalidEncounter", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithoutAuthenticatedUser_FailsUnauthorized()
    {
        var currentUser = new FakeCurrentUserService { UserId = null };
        var handler = new PrescribeMedicationCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeCurrentEmployeeResolver(), new FakePhysicianClinicalStatusProvider());

        var command = new PrescribeMedicationCommand(
            _patientId, _encounterId, "Amoxicillin", "500mg", MedicationRoute.Oral, "Three times daily", new DateOnly(2026, 1, 1),
            MedicationSource.Outpatient, null, null, null, null, null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Auth.Unauthenticated", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
