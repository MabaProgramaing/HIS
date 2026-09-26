using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.Acceptance;
using GreenLand.Application.Features.Pharmacy.ColdChain;
using GreenLand.Application.Features.Pharmacy.Analytics;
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
/// The dashboards and analytics (spec §46). Everything is computed from the records the pipeline
/// already keeps, so these tests drive the real pipeline and then assert on what it reports.
/// </summary>
public class PharmacyAnalyticsTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private InventoryStockGateway Gateway() => new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

    private GetOperationalDashboardQueryHandler Operational() => new(_fixture.DbContext, _clock);

    private GetSafetyDashboardQueryHandler Safety() => new(_fixture.DbContext, _clock);

    private GetConsumptionReportQueryHandler Consumption() => new(_fixture.DbContext, _clock);

    private GetTurnaroundReportQueryHandler Turnaround() => new(_fixture.DbContext, _clock);

    private GetWorkloadReportQueryHandler Workload() => new(_fixture.DbContext, _clock);

    private GetTurnaroundPercentilesQueryHandler Percentiles() => new(_fixture.DbContext, _clock);

    private LotSelectionService LotSelection() =>
        new(_fixture.DbContext, new PharmacyUnitConversionService(_fixture.DbContext), new LotSelectionPolicyResolver(_fixture.DbContext), new PharmaceuticalAcceptanceGate(_fixture.DbContext), new ColdChainGate(_fixture.DbContext), _clock);

    private FinalizeDispenseCommandHandler DispenseHandler() =>
        new(
            _fixture.UnitOfWork, _fixture.DbContext, Gateway(), new ControlledDrugRegistrar(_fixture.DbContext),
            _fixture.DocumentNumberGenerator, _currentUser, _clock,
            new PharmacyUnitConversionService(_fixture.DbContext),
            LotSelection(), PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.RefillGate(_fixture, _clock), PharmacyTestData.HighAlertPolicies(_fixture),
            _fixture.ConcurrencyLock);

    private VerifyPharmacyOrderCommandHandler VerifyHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock, Options.Create(new PharmacyOptions()), PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.DecisionSupport(_fixture), PharmacyTestData.CdsRules(_fixture));

    // ---- Operational ------------------------------------------------------------------------------

    [Fact]
    public async Task Operational_CountsWhatIsWaitingAndHowLongTheUrgentOneHasWaited()
    {
        var world = await BuildWorldAsync(priority: OrderPriority.Stat);

        _clock.UtcNow = _clock.UtcNow.AddMinutes(45);

        var result = await Operational().Handle(new GetOperationalDashboardQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.AwaitingVerification);
        Assert.Equal(1, result.Value.UrgentAwaitingVerification);
        Assert.Equal(45, result.Value.OldestUrgentWaitMinutes);
        Assert.Equal(0, result.Value.ReadyForDelivery);
        Assert.Equal(world.LocationId, world.LocationId);
    }

    [Fact]
    public async Task Operational_AfterDispensing_MovesTheOrderOutOfTheQueueAndIntoDelivery()
    {
        var world = await BuildWorldAsync();
        await VerifyAndDispenseAsync(world);

        var result = await Operational().Handle(new GetOperationalDashboardQuery(), CancellationToken.None);

        Assert.Equal(0, result.Value.AwaitingVerification);
        Assert.Equal(1, result.Value.ReadyForDelivery);
    }

    [Fact]
    public async Task Operational_ScopedToAnotherLocation_SeesNothing()
    {
        await BuildWorldAsync();

        var result = await Operational().Handle(
            new GetOperationalDashboardQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(0, result.Value.AwaitingVerification);
    }

    // ---- Safety -----------------------------------------------------------------------------------

    [Fact]
    public async Task Safety_WithNoDecidedInterventions_ReportsANullAcceptanceRateRatherThanZero()
    {
        await BuildWorldAsync();

        var result = await Safety().Handle(new GetSafetyDashboardQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.InterventionAcceptanceRate);
        Assert.Equal(0, result.Value.InterventionsRaised);
    }

    [Fact]
    public async Task Safety_ReportsTheAcceptanceRateOverDecidedInterventionsOnly()
    {
        var world = await BuildWorldAsync();

        AddIntervention(world, InterventionOutcome.Accepted);
        AddIntervention(world, InterventionOutcome.Rejected);
        AddIntervention(world, InterventionOutcome.Pending);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await Safety().Handle(new GetSafetyDashboardQuery(), CancellationToken.None);

        Assert.Equal(3, result.Value.InterventionsRaised);
        Assert.Equal(1, result.Value.InterventionsPending);
        Assert.Equal(50m, result.Value.InterventionAcceptanceRate);
    }

    [Fact]
    public async Task Safety_CountsAVerificationMadeWithDegradedDecisionSupport()
    {
        var world = await BuildWorldAsync();

        var verified = await VerifyHandler().Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.Verified, null, true, null),
            CancellationToken.None);

        Assert.True(verified.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await Safety().Handle(new GetSafetyDashboardQuery(), CancellationToken.None);

        Assert.Equal(1, result.Value.DegradedDecisionSupportVerifications);
    }

    // ---- Consumption ------------------------------------------------------------------------------

    [Fact]
    public async Task Consumption_ReportsWhatWentOutForThePeriod()
    {
        var world = await BuildWorldAsync();
        await VerifyAndDispenseAsync(world);

        var result = await Consumption().Handle(new GetConsumptionReportQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var row = Assert.Single(result.Value.Rows);

        Assert.Equal(20m, row.QuantityDispensed);
        Assert.Equal(0m, row.QuantityReturned);
        Assert.Equal(20m, row.NetQuantity);
        Assert.Equal(1, row.PatientCount);
        Assert.Equal(20m, result.Value.TotalDispensed);
    }

    [Fact]
    public async Task Consumption_OutsideThePeriod_ReportsNothing()
    {
        var world = await BuildWorldAsync();
        await VerifyAndDispenseAsync(world);

        var result = await Consumption().Handle(
            new GetConsumptionReportQuery(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31)),
            CancellationToken.None);

        Assert.Empty(result.Value.Rows);
    }

    // ---- Turnaround -------------------------------------------------------------------------------

    [Fact]
    public async Task Turnaround_MeasuresFromWhenTheOrderArrived()
    {
        var world = await BuildWorldAsync();

        _clock.UtcNow = _clock.UtcNow.AddMinutes(30);
        await VerifyAsync(world);

        _clock.UtcNow = _clock.UtcNow.AddMinutes(30);
        await DispenseAsync(world);

        var result = await Turnaround().Handle(new GetTurnaroundReportQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.OrdersReceived);
        Assert.Equal(1, result.Value.OrdersVerified);
        Assert.Equal(1, result.Value.OrdersDispensed);
        Assert.Equal(30m, result.Value.MedianVerificationMinutes);
        Assert.Equal(60m, result.Value.MedianDispenseMinutes);
        Assert.Equal(1, result.Value.VerifiedWithinTargetCount);
    }

    [Fact]
    public async Task Turnaround_WithATighterTarget_CountsTheOrderAsMissed()
    {
        var world = await BuildWorldAsync();

        _clock.UtcNow = _clock.UtcNow.AddMinutes(30);
        await VerifyAsync(world);

        var result = await Turnaround().Handle(
            new GetTurnaroundReportQuery(TargetMinutes: 15), CancellationToken.None);

        Assert.Equal(0, result.Value.VerifiedWithinTargetCount);
    }

    [Fact]
    public async Task Turnaround_WithNothingInThePeriod_ReportsNullsRatherThanZeroes()
    {
        await BuildWorldAsync();

        var result = await Turnaround().Handle(
            new GetTurnaroundReportQuery(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31)),
            CancellationToken.None);

        Assert.Equal(0, result.Value.OrdersReceived);
        Assert.Null(result.Value.MedianVerificationMinutes);
    }

    // ---- Workload ---------------------------------------------------------------------------------

    [Fact]
    public async Task Workload_ByLocation_AttributesTheVerificationAndTheDispense()
    {
        var world = await BuildWorldAsync();
        await VerifyAndDispenseAsync(world);

        var result = await Workload().Handle(new GetWorkloadReportQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var row = Assert.Single(result.Value);

        Assert.Equal(world.LocationId, row.PharmacyLocationId);
        Assert.Equal(1, row.VerificationCount);
        Assert.Equal(1, row.DispenseCount);
    }

    [Fact]
    public async Task Workload_ByStaff_AttributesToThePharmacist()
    {
        var world = await BuildWorldAsync();
        await VerifyAndDispenseAsync(world);

        var result = await Workload().Handle(new GetWorkloadReportQuery(ByStaff: true), CancellationToken.None);

        var row = Assert.Single(result.Value);

        Assert.Equal(world.PharmacistId, row.UserId);
        Assert.Equal(1, row.VerificationCount);
        Assert.Equal(1, row.DispenseCount);
    }

    // ---- Helpers ----------------------------------------------------------------------------------

    private void AddIntervention(World world, InterventionOutcome outcome)
    {
        var intervention = ClinicalPharmacyIntervention.Create(
            world.PatientId, InterventionType.DoseAdjustment, VerificationIssueSeverity.Significant,
            "Reduce the dose.", world.PharmacistId, _clock.UtcNow);

        if (outcome is not InterventionOutcome.Pending)
            intervention.RecordOutcome(outcome, "Agreed.", world.PharmacistId, _clock.UtcNow);

        _fixture.DbContext.ClinicalPharmacyInterventions.Add(intervention);
    }

    private async Task VerifyAsync(World world)
    {
        var result = await VerifyHandler().Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.Verified, null, false, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task DispenseAsync(World world)
    {
        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 20m, world.LotId)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    // ---- Percentiles and filters (spec §46.4; HIS-122) --------------------------------------------

    [Fact]
    public async Task TurnaroundPercentiles_ReportTheSameVolumeAsTheReportBesideThem_AndAddTheTail()
    {
        var world = await BuildWorldAsync();
        await VerifyAndDispenseAsync(world);

        var existing = await Turnaround().Handle(new GetTurnaroundReportQuery(), CancellationToken.None);
        var percentiles = await Percentiles().Handle(new GetTurnaroundPercentilesQuery(), CancellationToken.None);

        Assert.True(percentiles.IsSuccess, percentiles.IsFailure ? percentiles.FirstError.Message : null);

        // The two reports must agree about how many orders they are talking about, or a manager
        // reading them side by side has no way to tell which one is wrong.
        Assert.Equal(existing.Value.OrdersReceived, percentiles.Value.OrdersReceived);

        var verification = Assert.Single(percentiles.Value.Steps, s => s.Step == TurnaroundSteps.Verification);
        Assert.Equal(existing.Value.OrdersVerified, verification.Count);

        // One order, so every percentile is that order — and p50 is the existing median.
        Assert.Equal(existing.Value.MedianVerificationMinutes, verification.P50Minutes);
        Assert.Equal(verification.P50Minutes, verification.P90Minutes);
        Assert.Equal(verification.P90Minutes, verification.P99Minutes);
    }

    [Fact]
    public async Task TurnaroundPercentiles_WithNothingInThePeriod_ReportNoStepsRatherThanZeroes()
    {
        await BuildWorldAsync();

        var report = await Percentiles().Handle(
            new GetTurnaroundPercentilesQuery(new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 31)),
            CancellationToken.None);

        Assert.True(report.IsSuccess);
        Assert.Equal(0, report.Value.OrdersReceived);
        Assert.Empty(report.Value.Steps);
    }

    [Fact]
    public async Task TurnaroundPercentiles_FilterByPharmacist_AndSomebodyElsesWorkIsNotCounted()
    {
        var world = await BuildWorldAsync();
        await VerifyAndDispenseAsync(world);

        var mine = await Percentiles().Handle(
            new GetTurnaroundPercentilesQuery(PharmacistUserId: world.PharmacistId), CancellationToken.None);

        Assert.Equal(1, Assert.Single(mine.Value.Steps, s => s.Step == TurnaroundSteps.Verification).Count);

        // The orders are still received in the period -- that is not a pharmacist's doing -- but
        // nobody else verified any of them.
        var somebodyElse = await Percentiles().Handle(
            new GetTurnaroundPercentilesQuery(PharmacistUserId: Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(mine.Value.OrdersReceived, somebodyElse.Value.OrdersReceived);
        Assert.Equal(0, Assert.Single(somebodyElse.Value.Steps, s => s.Step == TurnaroundSteps.Verification).Count);
        Assert.Null(Assert.Single(somebodyElse.Value.Steps, s => s.Step == TurnaroundSteps.Verification).P90Minutes);
    }

    [Fact]
    public async Task TurnaroundPercentiles_ScopedToAnotherLocation_SeeNothing()
    {
        var world = await BuildWorldAsync();
        await VerifyAndDispenseAsync(world);

        var elsewhere = await Percentiles().Handle(
            new GetTurnaroundPercentilesQuery(PharmacyLocationId: Guid.NewGuid()), CancellationToken.None);

        Assert.True(elsewhere.IsSuccess);
        Assert.Equal(0, elsewhere.Value.OrdersReceived);
    }

    [Fact]
    public async Task TurnaroundPercentiles_APeriodThatEndsBeforeItStarts_IsRefused_RatherThanReturningNothingQuietly()
    {
        await BuildWorldAsync();

        var backwards = await Percentiles().Handle(
            new GetTurnaroundPercentilesQuery(new DateOnly(2026, 6, 30), new DateOnly(2026, 6, 1)),
            CancellationToken.None);

        // An empty report and an impossible question look identical to a reader.
        Assert.True(backwards.IsFailure);
        Assert.Equal("Turnaround.BadPeriod", backwards.FirstError.Code);
    }

    [Fact]
    public async Task Workload_FiltersByLocationAndByStaffMember()
    {
        var world = await BuildWorldAsync();
        await VerifyAndDispenseAsync(world);

        var here = await Workload().Handle(
            new GetWorkloadReportQuery(PharmacyLocationId: world.LocationId), CancellationToken.None);

        Assert.Equal(1, Assert.Single(here.Value).VerificationCount);

        var elsewhere = await Workload().Handle(
            new GetWorkloadReportQuery(PharmacyLocationId: Guid.NewGuid()), CancellationToken.None);

        Assert.Empty(elsewhere.Value);

        var mine = await Workload().Handle(
            new GetWorkloadReportQuery(ByStaff: true, UserId: world.PharmacistId), CancellationToken.None);

        Assert.Equal(world.PharmacistId, Assert.Single(mine.Value).UserId);

        var somebodyElse = await Workload().Handle(
            new GetWorkloadReportQuery(ByStaff: true, UserId: Guid.NewGuid()), CancellationToken.None);

        Assert.Empty(somebodyElse.Value);
    }

    private async Task VerifyAndDispenseAsync(World world)
    {
        await VerifyAsync(world);
        await DispenseAsync(world);
    }

    private async Task<World> BuildWorldAsync(OrderPriority priority = OrderPriority.Routine)
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        _fixture.DbContext.AppUsers.Add(pharmacist);
        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        await _fixture.DbContext.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Outpatient, "Medication review", "Main", _clock.UtcNow, providerId: pharmacist.Id);
        _fixture.DbContext.Encounters.Add(encounter);

        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        _fixture.DbContext.Warehouses.Add(warehouse);
        await _fixture.DbContext.SaveChangesAsync();

        var location = PharmacyLocation.Create("OPD", "Outpatient Pharmacy", PharmacyServiceType.Outpatient, warehouse.Id);
        _fixture.DbContext.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create("AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        _fixture.DbContext.MedicationConcepts.Add(concept);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);
        await _fixture.DbContext.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "AMOX-A", "Amoxil", item.Id, 20m);
        _fixture.DbContext.MedicationProducts.Add(product);

        var lot = StockLot.Create(item.Id, "LOT-A", new DateOnly(2027, 1, 31));
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();

        _fixture.DbContext.StockBalances.Add(StockBalance.Create(
            item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, 200m));

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Amoxicillin", "500 mg", MedicationRoute.Oral, "TDS",
            new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Outpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        await _fixture.DbContext.SaveChangesAsync();

        var pharmacyOrder = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Amoxicillin 500 mg",
            MedicationRoute.Oral, new DateOnly(2026, 6, 1), _clock.UtcNow, concept.Id, priority: priority);
        pharmacyOrder.AssignToLocation(location.Id);
        _fixture.DbContext.PharmacyOrders.Add(pharmacyOrder);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return new World(pharmacyOrder.Id, patient.Id, product.Id, location.Id, lot.Id, pharmacist.Id);
    }

    private sealed record World(
        Guid OrderId, Guid PatientId, Guid ProductId, Guid LocationId, Guid LotId, Guid PharmacistId);

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }
}
