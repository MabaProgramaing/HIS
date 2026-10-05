using GreenLand.Application.Features.Pharmacy.CaseSupply;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The case supply arithmetic and its rules (spec §14; HIS-126), on the entity.
///
/// <para>
/// The numbers here are <b>counted, never derived</b>. Deriving one from the others would make the
/// variance always zero, which is the one thing this record must never do — it exists to say when
/// medicine is unaccounted for, in a record that ends in a controlled-drug register.
/// </para>
/// </summary>
public class CaseSupplyRuleTests
{
    private static readonly DateTimeOffset At = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);

    private static Domain.Entities.Pharmacy.CaseSupply Supply() =>
        Domain.Entities.Pharmacy.CaseSupply.Open(Guid.NewGuid(), Guid.NewGuid(), At, Guid.NewGuid());

    private static CaseSupplyLine Line(Domain.Entities.Pharmacy.CaseSupply supply, bool controlled = false) =>
        supply.Issue(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 10m, controlled);

    [Fact]
    public void TheVarianceIsWhatIsLeftOver_AndNothingIsInferred()
    {
        var supply = Supply();
        var line = Line(supply);

        line.Account(used: 6m, wasted: 2m, returned: 2m);
        Assert.Equal(0m, line.Variance);
        Assert.False(line.HasVariance);

        // Two vials unaccounted for.
        line.Account(used: 6m, wasted: 1m, returned: 1m);
        Assert.Equal(2m, line.Variance);
        Assert.True(line.HasVariance);
    }

    [Fact]
    public void MoreAccountedForThanWentOut_IsAlsoADiscrepancy()
    {
        var supply = Supply();
        var line = Line(supply);

        line.Account(used: 8m, wasted: 2m, returned: 3m);

        // Negative, and still a variance: a theatre returning more than it was given is as much a
        // question as one returning less.
        Assert.Equal(-3m, line.Variance);
        Assert.True(line.HasVariance);
    }

    [Fact]
    public void ASecondTripForTheSameProductIsMoreOfTheSameLine_NotASecondLine()
    {
        var supply = Supply();
        var productId = Guid.NewGuid();
        var conceptId = Guid.NewGuid();
        var itemId = Guid.NewGuid();

        supply.Issue(productId, conceptId, itemId, 10m, isControlled: false);
        supply.Issue(productId, conceptId, itemId, 5m, isControlled: false);

        // The count at the end is per product; two lines would make the anaesthetist count the same
        // vial twice.
        var line = Assert.Single(supply.Lines);
        Assert.Equal(15m, line.IssuedQuantity);
    }

    [Fact]
    public void AControlledCaseNeedsTwoSignatures_AndTheyMustBeDifferentPeople()
    {
        var supply = Supply();
        Line(supply, controlled: true);

        var anaesthetist = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => supply.Reconcile(At, anaesthetist, null, Guid.NewGuid()));
        Assert.Throws<ArgumentException>(() => supply.Reconcile(At, anaesthetist, anaesthetist, null));

        // A signature from the same person twice is not a second pair of eyes.
        Assert.Throws<ArgumentException>(() => supply.Reconcile(At, anaesthetist, anaesthetist, anaesthetist));

        supply.Reconcile(At, anaesthetist, anaesthetist, Guid.NewGuid());
        Assert.Equal(CaseSupplyStatus.Reconciled, supply.Status);
    }

    [Fact]
    public void ACaseWithNoControlledMedicine_NeedsNoWitness()
    {
        var supply = Supply();
        Line(supply);

        // The rule is policy, not ceremony: an ordinary case is counted by whoever is there.
        supply.Reconcile(At, Guid.NewGuid(), null, null);

        Assert.Equal(CaseSupplyStatus.Reconciled, supply.Status);
        Assert.Null(supply.WitnessUserId);
    }

    [Fact]
    public void CloseRefusesWhileAnyVarianceIsUnexplained()
    {
        var supply = Supply();
        var line = Line(supply);

        line.Account(used: 6m, wasted: 1m, returned: 1m);
        supply.Reconcile(At, Guid.NewGuid(), null, null);

        // A case that closes with medicine unaccounted for is exactly what this record prevents.
        var ex = Assert.Throws<InvalidOperationException>(() => supply.Close(At, Guid.NewGuid()));
        Assert.Contains("unaccounted for", ex.Message);

        line.ExplainVariance("Two ampoules broken on the floor; swept up and discarded.", null);

        supply.Close(At, Guid.NewGuid());
        Assert.Equal(CaseSupplyStatus.Closed, supply.Status);
    }

    [Fact]
    public void ClosingBeforeCountingBack_IsRefused()
    {
        var supply = Supply();
        Line(supply);

        Assert.Throws<InvalidOperationException>(() => supply.Close(At, Guid.NewGuid()));
    }

    [Fact]
    public void ALineThatBalances_HasNothingToExplain()
    {
        var supply = Supply();
        var line = Line(supply);

        line.Account(used: 10m, wasted: 0m, returned: 0m);

        // Offering a reason where there is no variance would let somebody paper over a later one.
        Assert.Throws<InvalidOperationException>(() => line.ExplainVariance("Just in case.", null));
    }

    [Fact]
    public void NothingIsIssuedToAClosedRecord_AndAClosedRecordCannotBeCancelled()
    {
        var supply = Supply();
        var line = Line(supply);

        line.Account(10m, 0m, 0m);
        supply.Reconcile(At, Guid.NewGuid(), null, null);
        supply.Close(At, Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() =>
            supply.Issue(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1m, false));

        Assert.Throws<InvalidOperationException>(() => supply.Cancel());
    }
}

/// <summary>
/// The case supply record against a real database (spec §14; HIS-126): the controlled register link
/// and the one place the anaesthetic chart and the supply record are compared.
/// </summary>
public class CaseSupplyTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 15, 9, 0, 0, TimeSpan.Zero));

    private OpenCaseSupplyCommandHandler Open() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock);

    private IssueToCaseCommandHandler Issue() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private AccountForCaseLineCommandHandler Account() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private ReconcileCaseSupplyCommandHandler Reconcile() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock);

    private CloseCaseSupplyCommandHandler Close() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock);

    private CaseSupplyQueryHandler Read() => new(_fixture.DbContext);

    [Fact]
    public async Task AControlledLine_ReachesTheRegisterAtClose_WithTheCountAndTheWitnessOnIt()
    {
        var world = await BuildAsync();

        var supplyId = await OpenAsync(world);
        var lineId = await IssueAsync(supplyId, world.ControlledProductId, 10m);

        // Six given, two wasted, two back: it balances.
        await AccountAsync(supplyId, lineId, used: 6m, wasted: 2m, returned: 2m);

        var reconciled = await Reconcile().Handle(
            new ReconcileCaseSupplyCommand(supplyId, world.AnaesthetistId, world.WitnessId), CancellationToken.None);
        Assert.True(reconciled.IsSuccess, reconciled.IsFailure ? reconciled.FirstError.Message : null);

        var closed = await Close().Handle(new CloseCaseSupplyCommand(supplyId), CancellationToken.None);
        Assert.True(closed.IsSuccess, closed.IsFailure ? closed.FirstError.Message : null);

        _fixture.DbContext.ChangeTracker.Clear();

        var entry = await _fixture.DbContext.ControlledDrugRegisterEntries.AsNoTracking().SingleAsync();

        // Used plus wasted left the hospital's stock; what came back re-enters by the ordinary
        // return path and is not a register movement here.
        Assert.Equal(8m, entry.Quantity);
        Assert.Equal(world.AnaesthetistId, entry.PerformedByUserId);
        Assert.Equal(world.WitnessId, entry.WitnessUserId);

        var line = await _fixture.DbContext.CaseSupplyLines.AsNoTracking().SingleAsync();
        Assert.Equal(entry.Id, line.ControlledRegisterEntryId);
    }

    [Fact]
    public async Task ALotOfAnotherProduct_IsRefused_AndOneOfThisProductIsCarried()
    {
        var world = await BuildAsync();
        var db = _fixture.DbContext;
        var ownItemId = await db.MedicationProducts.AsNoTracking()
            .Where(p => p.Id == world.ProductId)
            .Select(p => p.InventoryItemId)
            .SingleAsync();
        var otherItem = await PharmacyTestData.SeedDrugItemAsync(_fixture, "DRUG-OTHER");
        var ownLot = StockLot.Create(ownItemId, "OWN-1", new DateOnly(2027, 1, 31));
        var otherLot = StockLot.Create(otherItem.Id, "OTHER-1", new DateOnly(2027, 1, 31));
        db.StockLots.AddRange(ownLot, otherLot);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var supplyId = await OpenAsync(world);

        var wrong = await Issue().Handle(
            new IssueToCaseCommand(supplyId, world.ProductId, 2m, otherLot.Id), CancellationToken.None);
        Assert.Equal("CaseSupply.LotNotOfProduct", wrong.FirstError.Code);
        db.ChangeTracker.Clear();

        var right = await Issue().Handle(
            new IssueToCaseCommand(supplyId, world.ProductId, 2m, ownLot.Id), CancellationToken.None);
        Assert.True(right.IsSuccess, right.IsFailure ? right.FirstError.Message : null);
        db.ChangeTracker.Clear();

        var line = await db.CaseSupplyLines.AsNoTracking().SingleAsync();
        Assert.Equal("OWN-1", line.LotNumber);
    }

    [Fact]
    public async Task AnUncontrolledCase_WritesNothingToTheRegister()
    {
        var world = await BuildAsync();

        var supplyId = await OpenAsync(world);
        var lineId = await IssueAsync(supplyId, world.ProductId, 4m);
        await AccountAsync(supplyId, lineId, 4m, 0m, 0m);

        await Reconcile().Handle(new ReconcileCaseSupplyCommand(supplyId), CancellationToken.None);
        await Close().Handle(new CloseCaseSupplyCommand(supplyId), CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Empty(await _fixture.DbContext.ControlledDrugRegisterEntries.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task CloseIsRefusedWhileAVarianceIsUnexplained_AndSucceedsOnceItIs()
    {
        var world = await BuildAsync();

        var supplyId = await OpenAsync(world);
        var lineId = await IssueAsync(supplyId, world.ProductId, 10m);

        // Two unaccounted for.
        await AccountAsync(supplyId, lineId, used: 6m, wasted: 1m, returned: 1m);
        await Reconcile().Handle(new ReconcileCaseSupplyCommand(supplyId), CancellationToken.None);

        var refused = await Close().Handle(new CloseCaseSupplyCommand(supplyId), CancellationToken.None);

        Assert.True(refused.IsFailure);
        Assert.Equal("CaseSupply.Unreconciled", refused.FirstError.Code);

        await AccountAsync(supplyId, lineId, 6m, 1m, 1m, "Two ampoules broken on the floor.");

        var closed = await Close().Handle(new CloseCaseSupplyCommand(supplyId), CancellationToken.None);
        Assert.True(closed.IsSuccess, closed.IsFailure ? closed.FirstError.Message : null);
    }

    [Fact]
    public async Task AControlledCase_CannotBeReconciledWithoutAWitness()
    {
        var world = await BuildAsync();

        var supplyId = await OpenAsync(world);
        var lineId = await IssueAsync(supplyId, world.ControlledProductId, 10m);
        await AccountAsync(supplyId, lineId, 10m, 0m, 0m);

        var refused = await Reconcile().Handle(
            new ReconcileCaseSupplyCommand(supplyId, world.AnaesthetistId), CancellationToken.None);

        Assert.True(refused.IsFailure);
        Assert.Equal("CaseSupply.WitnessRequired", refused.FirstError.Code);
    }

    [Fact]
    public async Task AMedicineGivenOnTheChartButNeverIssued_IsSurfaced()
    {
        var world = await BuildAsync();

        var supplyId = await OpenAsync(world);
        await IssueAsync(supplyId, world.ProductId, 4m);

        // The chart records something the pharmacy never sent to this case.
        await ChartMedicationAsync(world, world.UnissuedDefinitionId, "Suxamethonium 100 mg");

        var read = await Read().Handle(new CaseSupplyQuery(world.SurgeryCaseId), CancellationToken.None);

        Assert.True(read.IsSuccess, read.IsFailure ? read.FirstError.Message : null);

        // A presence check, not a sum: the dose on the chart is free text and is never parsed.
        var unissued = Assert.Single(read.Value.GivenButNotIssued);
        Assert.Equal("Suxamethonium 100 mg", unissued.Description);
        Assert.Equal("100 mg", unissued.Dose);
    }

    [Fact]
    public async Task AMedicineGivenOnTheChartThatWasIssued_IsNotFlagged()
    {
        var world = await BuildAsync();

        var supplyId = await OpenAsync(world);
        await IssueAsync(supplyId, world.ProductId, 4m);

        await ChartMedicationAsync(world, world.IssuedDefinitionId, "Paracetamol 1 g");

        var read = await Read().Handle(new CaseSupplyQuery(world.SurgeryCaseId), CancellationToken.None);

        Assert.Empty(read.Value.GivenButNotIssued);
    }

    [Fact]
    public async Task ACaseCannotHaveTwoLiveSupplyRecords()
    {
        var world = await BuildAsync();
        await OpenAsync(world);

        var second = await Open().Handle(
            new OpenCaseSupplyCommand(world.SurgeryCaseId, world.LocationId), CancellationToken.None);

        // Two would let the same vial be counted on either, and the register would never balance.
        Assert.True(second.IsFailure);
        Assert.Equal("CaseSupply.AlreadyOpen", second.FirstError.Code);
    }

    // ---- The world ------------------------------------------------------------------------------

    private sealed record World(
        Guid SurgeryCaseId, Guid LocationId, Guid ProductId, Guid ControlledProductId,
        Guid IssuedDefinitionId, Guid UnissuedDefinitionId, Guid AnaesthetistId, Guid WitnessId,
        Guid AnaesthesiaRecordId);

    private async Task<Guid> OpenAsync(World world)
    {
        var opened = await Open().Handle(
            new OpenCaseSupplyCommand(world.SurgeryCaseId, world.LocationId), CancellationToken.None);

        Assert.True(opened.IsSuccess, opened.IsFailure ? opened.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        return opened.Value;
    }

    private async Task<Guid> IssueAsync(Guid supplyId, Guid productId, decimal quantity)
    {
        var issued = await Issue().Handle(
            new IssueToCaseCommand(supplyId, productId, quantity), CancellationToken.None);

        Assert.True(issued.IsSuccess, issued.IsFailure ? issued.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        return issued.Value;
    }

    private async Task AccountAsync(
        Guid supplyId, Guid lineId, decimal used, decimal wasted, decimal returned, string? reason = null)
    {
        var accounted = await Account().Handle(
            new AccountForCaseLineCommand(supplyId, lineId, used, wasted, returned, reason), CancellationToken.None);

        Assert.True(accounted.IsSuccess, accounted.IsFailure ? accounted.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task ChartMedicationAsync(World world, Guid definitionId, string description)
    {
        var db = _fixture.DbContext;

        // Added to its own set outright: a child handed to a tracked parent is inferred Modified
        // and the insert becomes an UPDATE of a row that was never written (HIS-104).
        db.AnaesthesiaEvents.Add(AnaesthesiaEvent.Create(
            world.AnaesthesiaRecordId, AnaesthesiaEventType.MedicationGiven, _clock.UtcNow, description,
            medicationDefinitionId: definitionId, dose: "100 mg", route: "IV"));

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
    }

    private async Task<World> BuildAsync()
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var anaesthetist = AppUser.Create(
            "anaesthetist", "hash", PersonName.Create("Ann", "Aesth"), ContactInfo.Create("anaes@example.test"));

        var witness = AppUser.Create(
            "witness", "hash", PersonName.Create("Wil", "Ness"), ContactInfo.Create("witness@example.test"));

        db.AppUsers.AddRange(anaesthetist, witness);
        _currentUser.UserId = anaesthetist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1980, 1, 1), BiologicalSex.Male);
        db.Patients.Add(patient);

        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync();

        var location = PharmacyLocation.Create("THEATRE", "Theatre Pharmacy", PharmacyServiceType.Inpatient, warehouse.Id);
        db.PharmacyLocations.Add(location);

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Surgery", "Main", _clock.UtcNow.AddDays(-1), providerId: anaesthetist.Id);
        db.Encounters.Add(encounter);
        await db.SaveChangesAsync();

        var surgeryCase = SurgeryCase.Book(
            patient.Id, "Appendicectomy", anaesthetist.Id, _clock.UtcNow, encounterId: encounter.Id);
        db.SurgeryCases.Add(surgeryCase);
        await db.SaveChangesAsync();

        var anaesthesia = AnaesthesiaRecord.StartAssessment(
            surgeryCase.Id, patient.Id, anaesthetist.Id, AnaesthesiaType.General);
        db.AnaesthesiaRecords.Add(anaesthesia);
        await db.SaveChangesAsync();

        // Two medication definitions: one the case is supplied with, one only the chart mentions.
        var issuedDefinition = MedicationDefinition.Create("PARA", "Paracetamol", "Paracetamol", "1 g", "IV");
        var unissuedDefinition = MedicationDefinition.Create("SUX", "Suxamethonium", "Suxamethonium", "100 mg", "IV");
        db.MedicationDefinitions.AddRange(issuedDefinition, unissuedDefinition);
        await db.SaveChangesAsync();

        var concept = MedicationConcept.Create(
            "PARA-1G", "Paracetamol", catalogs.DoseFormId, catalogs.RouteId,
            medicationDefinitionId: issuedDefinition.Id);

        var controlledConcept = MedicationConcept.Create(
            "FENT-100", "Fentanyl", catalogs.DoseFormId, catalogs.RouteId,
            isControlled: true, controlledCategoryItemId: catalogs.ControlledCategoryId);

        db.MedicationConcepts.AddRange(concept, controlledConcept);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture, "DRUG-1");
        await db.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "PARA-P", "Perfalgan", item.Id, 1m);
        var controlledProduct = MedicationProduct.Create(controlledConcept.Id, "FENT-P", "Fentanyl", item.Id, 1m);
        db.MedicationProducts.AddRange(product, controlledProduct);

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(
            surgeryCase.Id, location.Id, product.Id, controlledProduct.Id,
            issuedDefinition.Id, unissuedDefinition.Id, anaesthetist.Id, witness.Id, anaesthesia.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
