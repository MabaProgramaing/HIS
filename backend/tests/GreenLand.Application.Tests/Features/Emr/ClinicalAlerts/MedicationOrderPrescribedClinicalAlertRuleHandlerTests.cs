using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.ClinicalAlerts.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.ClinicalAlerts;

public class MedicationOrderPrescribedClinicalAlertRuleHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _encounterId;
    private readonly Guid _prescriberId;

    public MedicationOrderPrescribedClinicalAlertRuleHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _encounterId = encounter.Id;

        var prescriber = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Khalil"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(prescriber);
        _prescriberId = prescriber.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private MedicationOrderPrescribedClinicalAlertRuleHandler CreateHandler() => new(_fixture.DbContext);

    private MedicationOrder SeedMedicationOrder(string medicationName, MedicationOrderStatus status = MedicationOrderStatus.Active)
    {
        var order = MedicationOrder.Create(
            _patientId, _encounterId, medicationName, "500mg", MedicationRoute.Oral, "Twice daily",
            DateOnly.FromDateTime(DateTime.UtcNow), _prescriberId, MedicationSource.Outpatient);

        if (status == MedicationOrderStatus.Discontinued)
            order.Discontinue("No longer needed");

        _fixture.DbContext.MedicationOrders.Add(order);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return order;
    }

    private void SeedAllergy(string allergen, AllergyStatus status = AllergyStatus.Active)
    {
        var allergy = Allergy.Create(
            _patientId, AllergyCategory.Medication, allergen, "Hives", AllergySeverity.Moderate,
            AllergyCriticality.High, AllergyVerificationStatus.Confirmed, _prescriberId, DateTimeOffset.UtcNow);

        if (status != AllergyStatus.Active)
            allergy.ChangeStatus(status);

        _fixture.DbContext.Allergies.Add(allergy);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private Task HandlePrescribedEvent(MedicationOrder order) =>
        CreateHandler().Handle(
            new DomainEventNotification<MedicationOrderPrescribedDomainEvent>(
                new MedicationOrderPrescribedDomainEvent(order.Id, _patientId, _encounterId, order.MedicationName)),
            CancellationToken.None);

    [Fact]
    public async Task AllergyMatch_CreatesAllergyWarningAlert()
    {
        SeedAllergy("Penicillin");
        var order = SeedMedicationOrder("Penicillin");

        await HandlePrescribedEvent(order);

        var alert = await _fixture.DbContext.ClinicalAlerts.FirstOrDefaultAsync(a => a.PatientId == _patientId && a.AlertType == ClinicalAlertType.AllergyWarning);
        Assert.NotNull(alert);
        Assert.Equal(ClinicalAlertSeverity.Critical, alert!.Severity);
        Assert.Equal(nameof(MedicationOrder), alert.RelatedEntityType);
        Assert.Equal(order.Id, alert.RelatedEntityId);
    }

    [Fact]
    public async Task NoAllergyMatch_DoesNotCreateAllergyWarningAlert()
    {
        SeedAllergy("Latex");
        var order = SeedMedicationOrder("Ibuprofen");

        await HandlePrescribedEvent(order);

        var alert = await _fixture.DbContext.ClinicalAlerts.FirstOrDefaultAsync(a => a.PatientId == _patientId && a.AlertType == ClinicalAlertType.AllergyWarning);
        Assert.Null(alert);
    }

    [Fact]
    public async Task ResolvedAllergy_DoesNotCreateAllergyWarningAlert()
    {
        SeedAllergy("Penicillin", AllergyStatus.Resolved);
        var order = SeedMedicationOrder("Penicillin");

        await HandlePrescribedEvent(order);

        var alert = await _fixture.DbContext.ClinicalAlerts.FirstOrDefaultAsync(a => a.PatientId == _patientId && a.AlertType == ClinicalAlertType.AllergyWarning);
        Assert.Null(alert);
    }

    [Fact]
    public async Task DuplicateActiveOrder_CreatesDuplicateOrderAlert()
    {
        SeedMedicationOrder("Amoxicillin");
        var secondOrder = SeedMedicationOrder("Amoxicillin");

        await HandlePrescribedEvent(secondOrder);

        var alert = await _fixture.DbContext.ClinicalAlerts.FirstOrDefaultAsync(a => a.PatientId == _patientId && a.AlertType == ClinicalAlertType.DuplicateOrder);
        Assert.NotNull(alert);
        Assert.Equal(ClinicalAlertSeverity.Warning, alert!.Severity);
        Assert.Equal(secondOrder.Id, alert.RelatedEntityId);
    }

    [Fact]
    public async Task DuplicateActiveOrder_IsCaseInsensitive()
    {
        SeedMedicationOrder("amoxicillin");
        var secondOrder = SeedMedicationOrder("AMOXICILLIN");

        await HandlePrescribedEvent(secondOrder);

        var alert = await _fixture.DbContext.ClinicalAlerts.FirstOrDefaultAsync(a => a.PatientId == _patientId && a.AlertType == ClinicalAlertType.DuplicateOrder);
        Assert.NotNull(alert);
    }

    [Fact]
    public async Task DiscontinuedDuplicate_DoesNotCreateDuplicateOrderAlert()
    {
        SeedMedicationOrder("Amoxicillin", MedicationOrderStatus.Discontinued);
        var secondOrder = SeedMedicationOrder("Amoxicillin");

        await HandlePrescribedEvent(secondOrder);

        var alert = await _fixture.DbContext.ClinicalAlerts.FirstOrDefaultAsync(a => a.PatientId == _patientId && a.AlertType == ClinicalAlertType.DuplicateOrder);
        Assert.Null(alert);
    }

    [Fact]
    public async Task SingleOrder_DoesNotMatchItselfAsDuplicate()
    {
        var order = SeedMedicationOrder("Amoxicillin");

        await HandlePrescribedEvent(order);

        var alert = await _fixture.DbContext.ClinicalAlerts.FirstOrDefaultAsync(a => a.PatientId == _patientId && a.AlertType == ClinicalAlertType.DuplicateOrder);
        Assert.Null(alert);
    }

    public void Dispose() => _fixture.Dispose();
}
