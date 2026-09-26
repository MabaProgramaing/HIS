using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.Acceptance;
using GreenLand.Application.Features.Pharmacy.ColdChain;
using GreenLand.Application.Features.Pharmacy.ClinicalPharmacy;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using Microsoft.Extensions.Options;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The medication-safety rules that gate dispensing (spec §21, §22, §35): a high-alert, controlled or
/// hazardous medication does not leave the pharmacy on one pharmacist's say-so.
/// </summary>
public class HighAlertDispensingTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

    private LotSelectionService LotSelection() =>
        new(_fixture.DbContext, new PharmacyUnitConversionService(_fixture.DbContext), new LotSelectionPolicyResolver(_fixture.DbContext), new PharmaceuticalAcceptanceGate(_fixture.DbContext), new ColdChainGate(_fixture.DbContext), _clock);

    private FinalizeDispenseCommandHandler DispenseHandler() =>
        new(
            _fixture.UnitOfWork, _fixture.DbContext,
            new InventoryStockGateway(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator),
            new ControlledDrugRegistrar(_fixture.DbContext),
            _fixture.DocumentNumberGenerator, _currentUser, _clock,
            new PharmacyUnitConversionService(_fixture.DbContext),
            LotSelection(), PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.RefillGate(_fixture, _clock), PharmacyTestData.HighAlertPolicies(_fixture),
            _fixture.ConcurrencyLock);

    [Fact]
    public async Task HighAlertMedication_WithoutAnIndependentCheck_IsRefused()
    {
        var world = await BuildAsync(isHighAlert: true);

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 5m, world.LotId)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Dispense.DoubleCheckRequired", result.FirstError.Code);
    }

    [Fact]
    public async Task HighAlertMedication_WithAnIndependentCheck_Dispenses()
    {
        var world = await BuildAsync(isHighAlert: true);

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 5m, world.LotId)],
                CheckedByUserId: world.CheckerId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var dispense = await _fixture.DbContext.Dispenses.AsNoTracking().FirstAsync(d => d.Id == result.Value);
        Assert.Equal(world.CheckerId, dispense.CheckedByUserId);
    }

    [Fact]
    public async Task SelfCheck_IsRefused()
    {
        // A double check the dispenser performs on themselves is not a check.
        var world = await BuildAsync(isHighAlert: true);

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 5m, world.LotId)],
                CheckedByUserId: _currentUser.UserId),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Dispense.SelfCheck", result.FirstError.Code);
    }

    [Fact]
    public async Task OrdinaryMedication_NeedsNoIndependentCheck()
    {
        var world = await BuildAsync(isHighAlert: false);

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 5m, world.LotId)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task VerificationContext_NamesTheLookAlikeSiblings()
    {
        // A LASA warning that does not say what it could be confused with is just an icon (spec §21).
        var world = await BuildAsync(isHighAlert: false, lasaGroup: true);

        var handler = new GetVerificationContextQueryHandler(_fixture.DbContext, _clock, Options.Create(new PharmacyOptions()));
        var result = await handler.Handle(new GetVerificationContextQuery(world.OrderId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains("Amlodipine 5 mg", result.Value.LasaSiblings);
    }

    [Fact]
    public async Task VerificationContext_SaysWhenTheKnowledgeBaseIsEmpty()
    {
        // "No findings" and "nothing could be checked" are different answers (spec §17).
        var world = await BuildAsync(isHighAlert: false);

        var handler = new GetVerificationContextQueryHandler(_fixture.DbContext, _clock, Options.Create(new PharmacyOptions()));
        var result = await handler.Handle(new GetVerificationContextQuery(world.OrderId), CancellationToken.None);

        Assert.True(result.Value.DecisionSupportUnavailable);
        Assert.Empty(result.Value.DecisionSupportFindings);
    }

    [Fact]
    public async Task VerificationContext_ImportsAnEmrAlertAsAFinding()
    {
        var world = await BuildAsync(isHighAlert: false);

        _fixture.DbContext.MedicationDoseRules.Add(MedicationDoseRule.Create(
            world.MedicationDefinitionId, "Amoxicillin", "mg", "Hospital formulary", maxSingleDose: 1000m));

        _fixture.DbContext.ClinicalAlerts.Add(ClinicalAlert.Create(
            world.PatientId, ClinicalAlertType.DoseOutOfRange, ClinicalAlertSeverity.Critical,
            "Dose is above the maximum single dose of 1000 mg.", "DoseRuleEngine", 2,
            relatedEntityType: "MedicationOrder", relatedEntityId: world.MedicationOrderId));

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetVerificationContextQueryHandler(_fixture.DbContext, _clock, Options.Create(new PharmacyOptions()));
        var result = await handler.Handle(new GetVerificationContextQuery(world.OrderId), CancellationToken.None);

        var finding = Assert.Single(result.Value.DecisionSupportFindings);
        Assert.Equal(VerificationIssueType.DoseOutOfRange, finding.IssueType);
        // Critical maps to Contraindicated, the band that requires a coded override reason.
        Assert.Equal(VerificationIssueSeverity.Contraindicated, finding.Severity);
        Assert.Equal("DoseRuleEngine", finding.RuleSource);
        Assert.False(result.Value.DecisionSupportUnavailable);
    }

    [Fact]
    public async Task InterventionStatistics_ExcludePendingFromTheAcceptanceRate()
    {
        var world = await BuildAsync(isHighAlert: false);

        var record = new RecordInterventionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);
        var outcome = new RecordInterventionOutcomeCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

        var accepted = await record.Handle(
            new RecordInterventionCommand(
                world.PatientId, InterventionType.RenalAdjustment, VerificationIssueSeverity.Significant, "Reduce dose."),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var rejected = await record.Handle(
            new RecordInterventionCommand(
                world.PatientId, InterventionType.DurationOfTherapy, VerificationIssueSeverity.Monitor, "Stop at day 7."),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        // A third stays pending and must not dilute the rate.
        await record.Handle(
            new RecordInterventionCommand(
                world.PatientId, InterventionType.IvToOralSwitch, VerificationIssueSeverity.Informational, "Switch to oral."),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await outcome.Handle(
            new RecordInterventionOutcomeCommand(accepted.Value, InterventionOutcome.Accepted, null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await outcome.Handle(
            new RecordInterventionOutcomeCommand(rejected.Value, InterventionOutcome.Rejected, "Continuing as prescribed."),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var stats = new GetInterventionStatisticsQueryHandler(_fixture.DbContext);
        var result = await stats.Handle(new GetInterventionStatisticsQuery(), CancellationToken.None);

        Assert.Equal(3, result.Value.Total);
        Assert.Equal(1, result.Value.Pending);
        Assert.Equal(2, result.Value.Decided);
        Assert.Equal(50m, result.Value.AcceptanceRate);
    }

    [Fact]
    public async Task InterventionStatistics_ReportNoRateWhenNothingHasBeenDecided()
    {
        // Zero percent would read as rejection; an empty denominator is not the same thing.
        var world = await BuildAsync(isHighAlert: false);

        var record = new RecordInterventionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);
        await record.Handle(
            new RecordInterventionCommand(
                world.PatientId, InterventionType.Other, VerificationIssueSeverity.Informational, "Monitor potassium."),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var stats = new GetInterventionStatisticsQueryHandler(_fixture.DbContext);
        var result = await stats.Handle(new GetInterventionStatisticsQuery(), CancellationToken.None);

        Assert.Null(result.Value.AcceptanceRate);
    }

    [Fact]
    public async Task Intervention_AgainstAnotherPatientsOrder_IsRefused()
    {
        var world = await BuildAsync(isHighAlert: false);

        var otherPatient = Patient.Create(PersonName.Create("Other", "Patient"), new DateOnly(1985, 3, 3), BiologicalSex.Male);
        _fixture.DbContext.Patients.Add(otherPatient);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var record = new RecordInterventionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);
        var result = await record.Handle(
            new RecordInterventionCommand(
                otherPatient.Id, InterventionType.Other, VerificationIssueSeverity.Informational, "Note.",
                PharmacyOrderId: world.OrderId),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Intervention.OrderPatientMismatch", result.FirstError.Code);
    }

    // ---- Fixture -----------------------------------------------------------------------------

    private sealed record World(
        Guid OrderId, Guid ProductId, Guid LocationId, Guid LotId, Guid CheckerId,
        Guid PatientId, Guid MedicationOrderId, Guid MedicationDefinitionId);

    private async Task<World> BuildAsync(bool isHighAlert, bool lasaGroup = false)
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var lasaCatalog = ClinicalCatalog.Create("lasa-group", "LASA Groups", null, null, isSystem: true);
        _fixture.DbContext.ClinicalCatalogs.Add(lasaCatalog);
        await _fixture.DbContext.SaveChangesAsync();

        var lasaItem = ClinicalCatalogItem.Create(lasaCatalog.Id, "AMLO-AMIO", "Amlodipine / Amiodarone");
        _fixture.DbContext.ClinicalCatalogItems.Add(lasaItem);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        var checker = AppUser.Create(
            "checker", "hash", PersonName.Create("Check", "Er"), ContactInfo.Create("checker@example.test"));
        _fixture.DbContext.AppUsers.AddRange(pharmacist, checker);
        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        await _fixture.DbContext.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow, providerId: pharmacist.Id);
        _fixture.DbContext.Encounters.Add(encounter);

        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        _fixture.DbContext.Warehouses.Add(warehouse);

        var definition = MedicationDefinition.Create("EMR-AMOX", "Amoxicillin");
        _fixture.DbContext.MedicationDefinitions.Add(definition);
        await _fixture.DbContext.SaveChangesAsync();

        var location = PharmacyLocation.Create("IPD", "Inpatient Pharmacy", PharmacyServiceType.Inpatient, warehouse.Id);
        _fixture.DbContext.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create(
            "AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId,
            isHighAlert: isHighAlert,
            lasaGroupItemId: lasaGroup ? lasaItem.Id : null,
            medicationDefinitionId: definition.Id);
        _fixture.DbContext.MedicationConcepts.Add(concept);

        if (lasaGroup)
        {
            _fixture.DbContext.MedicationConcepts.Add(MedicationConcept.Create(
                "AMLO-5", "Amlodipine", catalogs.DoseFormId, catalogs.RouteId,
                strengthDisplay: "5 mg", lasaGroupItemId: lasaItem.Id));
        }

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);
        await _fixture.DbContext.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "AMOX-A", "Amoxil", item.Id, 20m);
        _fixture.DbContext.MedicationProducts.Add(product);

        var lot = StockLot.Create(item.Id, "LOT-A", new DateOnly(2027, 1, 31));
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();

        _fixture.DbContext.StockBalances.Add(StockBalance.Create(
            item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, 100m));

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Amoxicillin", "500 mg", MedicationRoute.Oral, "TDS",
            new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Inpatient,
            medicationDefinitionId: definition.Id);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        await _fixture.DbContext.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Amoxicillin 500 mg", MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), _clock.UtcNow, concept.Id);
        order.AssignToLocation(location.Id);
        order.MarkReadyForPreparation(DateTimeOffset.UtcNow);
        _fixture.DbContext.PharmacyOrders.Add(order);

        _fixture.DbContext.PharmacyVerifications.Add(PharmacyVerification.Create(
            order.Id, 1, pharmacist.Id, VerificationOutcome.Verified, _clock.UtcNow));

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return new World(
            order.Id, product.Id, location.Id, lot.Id, checker.Id,
            patient.Id, medicationOrder.Id, definition.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
