using GreenLand.Application.Features.Emr.MedicationReconciliations.Commands.PerformMedicationReconciliation;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.MedicationReconciliations;

public class PerformMedicationReconciliationCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _encounterId;
    private readonly Guid _medicationOrderId;
    private readonly Guid _clinicianId;

    public PerformMedicationReconciliationCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var encounter = Encounter.Create(_patientId, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _encounterId = encounter.Id;

        var clinician = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(clinician);
        _clinicianId = clinician.Id;

        var medicationOrder = MedicationOrder.Create(
            _patientId, _encounterId, "Amoxicillin", "500mg", MedicationRoute.Oral, "Three times daily",
            new DateOnly(2026, 1, 1), clinician.Id, MedicationSource.Outpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        _medicationOrderId = medicationOrder.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_PerformsReconciliation()
    {
        var currentUser = new FakeCurrentUserService { UserId = _clinicianId };
        var handler = new PerformMedicationReconciliationCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeDateTimeProvider());

        var command = new PerformMedicationReconciliationCommand(
            _patientId, _encounterId, _medicationOrderId, MedicationTransitionType.Admission, MedicationReconciliationClassification.Continue, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var reconciliation = await _fixture.DbContext.MedicationReconciliations.FindAsync(result.Value);
        Assert.NotNull(reconciliation);
        Assert.Equal(_clinicianId, reconciliation!.PerformedBy);
    }

    [Fact]
    public async Task Handle_WithMedicationOrderBelongingToDifferentPatient_FailsValidation()
    {
        var otherPatient = Patient.Create(PersonName.Create("Layla", "Salim"), new DateOnly(1988, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(otherPatient);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var currentUser = new FakeCurrentUserService { UserId = _clinicianId };
        var handler = new PerformMedicationReconciliationCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeDateTimeProvider());

        var command = new PerformMedicationReconciliationCommand(
            otherPatient.Id, _encounterId, _medicationOrderId, MedicationTransitionType.Admission, MedicationReconciliationClassification.Continue, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("MedicationReconciliation.InvalidMedicationOrder", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
