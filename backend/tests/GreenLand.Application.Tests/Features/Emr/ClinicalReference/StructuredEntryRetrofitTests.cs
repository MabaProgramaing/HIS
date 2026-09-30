using GreenLand.Application.Features.Emr.Allergies.Commands.RecordAllergy;
using GreenLand.Application.Features.Emr.ClinicalOrders.Commands.PlaceClinicalOrder;
using GreenLand.Application.Features.Emr.Diagnoses.Commands.AddDiagnosis;
using GreenLand.Application.Features.Emr.MedicationOrders.Commands.PrescribeMedication;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Seed;

namespace GreenLand.Application.Tests.Features.Emr.ClinicalReference;

/// <summary>
/// The either-reference-or-text contract added by the structured-data retrofit (policy §12/§16):
/// a submitted catalog/definition id resolves the display snapshot, an id from the wrong catalog
/// or an inactive entry is rejected, and legacy free-text submissions keep working.
/// </summary>
public class StructuredEntryRetrofitTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly Guid _patientId;
    private readonly Guid _encounterId;

    public StructuredEntryRetrofitTests()
    {
        ClinicalReferenceSeeder.SeedAsync(_fixture.DbContext).GetAwaiter().GetResult();

        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var recorder = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(recorder);
        _currentUser.UserId = recorder.Id;

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _encounterId = encounter.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task RecordAllergy_WithAllergenItemId_ResolvesNameSnapshot()
    {
        var allergenItem = _fixture.DbContext.ClinicalCatalogItems.First(i => i.Code == "PENICILLIN");
        var handler = new RecordAllergyCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, new FakeDateTimeProvider());

        var result = await handler.Handle(new RecordAllergyCommand(
            _patientId, AllergyCategory.Medication, null, "Hives", AllergySeverity.Severe, AllergyCriticality.High,
            AllergyVerificationStatus.Confirmed, null, null, allergenItem.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var allergy = await _fixture.DbContext.Allergies.FindAsync(result.Value);
        Assert.Equal("Penicillin", allergy!.Allergen);
        Assert.Equal(allergenItem.Id, allergy.AllergenItemId);
    }

    [Fact]
    public async Task RecordAllergy_WithItemFromWrongCatalog_IsRejected()
    {
        var wrongCatalogItem = _fixture.DbContext.ClinicalCatalogItems
            .First(i => _fixture.DbContext.ClinicalCatalogs.Any(c => c.Id == i.CatalogId && c.Code == "specialty"));
        var handler = new RecordAllergyCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, new FakeDateTimeProvider());

        var result = await handler.Handle(new RecordAllergyCommand(
            _patientId, AllergyCategory.Medication, null, "Hives", AllergySeverity.Severe, AllergyCriticality.High,
            AllergyVerificationStatus.Confirmed, null, null, wrongCatalogItem.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ClinicalReference.InvalidItem", result.FirstError.Code);
    }

    [Fact]
    public async Task PrescribeMedication_WithDefinitionId_ResolvesNameAndGeneric()
    {
        var definition = _fixture.DbContext.MedicationDefinitions.First(d => d.NameEn.StartsWith("Metformin"));
        var handler = new PrescribeMedicationCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, new FakeCurrentEmployeeResolver(), new FakePhysicianClinicalStatusProvider());

        var result = await handler.Handle(new PrescribeMedicationCommand(
            _patientId, _encounterId, null, "500 mg", MedicationRoute.Oral, "BID", new DateOnly(2026, 8, 1),
            MedicationSource.Inpatient, null, null, null, null, null, null, null, null,
            definition.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var order = await _fixture.DbContext.MedicationOrders.FindAsync(result.Value);
        Assert.Equal(definition.NameEn, order!.MedicationName);
        Assert.Equal(definition.Id, order.MedicationDefinitionId);
    }

    [Fact]
    public async Task PrescribeMedication_WithInactiveDefinition_IsRejected()
    {
        var definition = _fixture.DbContext.MedicationDefinitions.First(d => d.NameEn.StartsWith("Metformin"));
        definition.Deactivate();
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new PrescribeMedicationCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, new FakeCurrentEmployeeResolver(), new FakePhysicianClinicalStatusProvider());

        var result = await handler.Handle(new PrescribeMedicationCommand(
            _patientId, _encounterId, null, "500 mg", MedicationRoute.Oral, "BID", new DateOnly(2026, 8, 1),
            MedicationSource.Inpatient, null, null, null, null, null, null, null, null,
            definition.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task AddDiagnosis_WithDefinitionId_ResolvesTerminologySnapshot()
    {
        var definition = _fixture.DbContext.DiagnosisDefinitions.First(d => d.NameEn.Contains("Type 2 diabetes"));
        var handler = new AddDiagnosisCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, new FakeDateTimeProvider());

        var result = await handler.Handle(new AddDiagnosisCommand(
            _patientId, _encounterId, null, null, null, "T2DM, poorly controlled", DiagnosisType.Primary,
            null, null, definition.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var diagnosis = await _fixture.DbContext.Diagnoses.FindAsync(result.Value);
        Assert.Equal(definition.Id, diagnosis!.DiagnosisDefinitionId);
        Assert.Equal(definition.NameEn, diagnosis.Code.Display);
        Assert.False(string.IsNullOrWhiteSpace(diagnosis.Code.Code));
    }

    [Fact]
    public async Task PlaceOrder_WithLabTestDefinition_SetsOrderableNameSnapshot()
    {
        var definition = _fixture.DbContext.LabTestDefinitions.First();
        var handler = new PlaceClinicalOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, new FakeDateTimeProvider());

        var result = await handler.Handle(new PlaceClinicalOrderCommand(
            _patientId, _encounterId, OrderType.Laboratory, OrderPriority.Routine, "Rule out anemia",
            null, null, null, definition.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var order = await _fixture.DbContext.ClinicalOrders.FindAsync(result.Value);
        Assert.Equal(definition.Id, order!.LabTestDefinitionId);
        Assert.Equal(definition.NameEn, order.OrderableName);
    }

    public void Dispose() => _fixture.Dispose();
}
