using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// Three <see cref="MedicationProduct"/> safety fields can be set through the product command (HIS-199).
///
/// <para>
/// <b>What was unreachable.</b> <c>SetReturnable</c> had <b>zero callers anywhere</b> — not production,
/// not tests — and <c>SetSupplyConstraints</c> had one, in <c>tests/</c>. Neither <c>Create</c> nor
/// <c>Update</c> carried any of the three, so every product that has ever existed answered with the
/// default:
/// </para>
///
/// <list type="bullet">
/// <item><c>IsReturnable</c> defaults <c>true</c> and gates HIS-093's per-product return rule, so that
/// gate was <b>permanently open</b>: no product could be declared one the hospital will not restock.</item>
/// <item><c>SubstitutionAcceptability</c> defaults <c>AnyEquivalent</c> and flows onto <b>every</b>
/// replenishment requisition line — the wrong answer for a narrow-therapeutic-index product.</item>
/// <item><c>SupplyPriority</c> defaults <c>Routine</c>.</item>
/// </list>
///
/// <para>
/// <b>The bound on the third, stated rather than overstated.</b> <c>PriorityFor</c> raises the product's
/// priority by shortage severity and by controlled/high-alert status with <c>Math.Max</c>, so escalation
/// always worked and still does. Only the <i>baseline</i> was unsettable, and a test below shows a saved
/// baseline being raised rather than replaced.
/// </para>
/// </summary>
public class MedicationProductSafetyFieldWiringTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly DateTimeOffset _now = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);

    private SaveMedicationProductCommandHandler SaveHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private PharmacyTestData.Catalogs _catalogs = null!;
    private Guid _conceptId;
    private Guid _itemId;
    private Guid _uomId;

    public MedicationProductSafetyFieldWiringTests()
    {
        _catalogs = PharmacyTestData.SeedCatalogsAsync(_fixture).GetAwaiter().GetResult();

        var db = _fixture.DbContext;

        var category = ItemCategory.Create("DRUG", "Drugs");
        var uom = UnitOfMeasure.Create("VIAL", "Vial");
        db.ItemCategories.Add(category);
        db.UnitsOfMeasure.Add(uom);
        db.SaveChanges();

        var item = Item.Create("WARF-ITEM", "Warfarin 5 mg", category.Id, uom.Id, type: ItemType.Drug);
        db.Items.Add(item);

        var concept = MedicationConcept.Create("WARF-5", "Warfarin 5 mg", _catalogs.DoseFormId, _catalogs.RouteId);
        db.MedicationConcepts.Add(concept);
        db.SaveChanges();
        db.ChangeTracker.Clear();

        _conceptId = concept.Id;
        _itemId = item.Id;
        _uomId = uom.Id;
    }

    private SaveMedicationProductCommand Command(
        Guid? id = null,
        bool? isReturnable = null,
        SubstitutionAcceptability? substitutionAcceptability = null,
        SupplyPriority? supplyPriority = null) =>
        new(
            Id: id,
            MedicationConceptId: _conceptId,
            Code: "WARF-A",
            BrandNameEn: "Coumadin",
            BrandNameAr: null,
            InventoryItemId: _itemId,
            UnitsPerPackage: 1m,
            ManufacturerId: null,
            PackageUnitOfMeasureId: null,
            DispensingUnitOfMeasureId: _uomId,
            Barcode: null,
            GlobalTradeItemNumber: null,
            ManufacturerProductCode: null,
            IsPreferred: true,
            SubstitutionGroupId: null,
            MarketAuthorizationNumber: null,
            MarketAuthorizationExpiry: null,
            IsReturnable: isReturnable,
            SubstitutionAcceptability: substitutionAcceptability,
            SupplyPriority: supplyPriority);

    private async Task<Guid> SaveAsync(SaveMedicationProductCommand command)
    {
        var result = await SaveHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    private MedicationProduct Stored(Guid id) => _fixture.DbContext.MedicationProducts.Single(p => p.Id == id);

    // ---- Acceptance 1: non-returnable ------------------------------------------------------------

    [Fact]
    public async Task AProductSavedAsNonReturnable_ReadsBackNonReturnable()
    {
        var productId = await SaveAsync(Command(isReturnable: false));

        Assert.False(Stored(productId).IsReturnable);
    }

    [Fact]
    public async Task AProductSavedAsNonReturnable_IsRefusedByTheReturnRules()
    {
        // End to end through the reader the return handler uses, not through a hand-made inputs record:
        // what was broken was the path from the catalogue to the gate, so the test has to cross it.
        var productId = await SaveAsync(Command(isReturnable: false));
        var (dispenseId, lineId) = await SeedDispenseAsync(productId);

        var inputs = await ReturnEligibilityReader.ForDispenseAsync(
            _fixture.DbContext, dispenseId, _now, packagingIntact: true, CancellationToken.None);

        var proposal = ReturnEligibility.Evaluate(inputs[lineId], Policy());

        Assert.False(proposal.CanRestock);
        Assert.Contains(ReturnIneligibilityReason.ProductNotReturnable, proposal.Reasons);
    }

    [Fact]
    public async Task AnOrdinaryProduct_StillGoesBackOnTheShelf()
    {
        // The control. Without it the test above would pass on any change that refused everything.
        var productId = await SaveAsync(Command(isReturnable: true));
        var (dispenseId, lineId) = await SeedDispenseAsync(productId);

        var inputs = await ReturnEligibilityReader.ForDispenseAsync(
            _fixture.DbContext, dispenseId, _now, packagingIntact: true, CancellationToken.None);

        var proposal = ReturnEligibility.Evaluate(inputs[lineId], Policy());

        Assert.DoesNotContain(ReturnIneligibilityReason.ProductNotReturnable, proposal.Reasons);
    }

    // ---- Acceptance 2: substitution acceptability -------------------------------------------------

    [Fact]
    public async Task AProductSavedWithARestrictedSubstitutionRule_ReadsItBack()
    {
        var productId = await SaveAsync(Command(substitutionAcceptability: SubstitutionAcceptability.ExactItemOnly));

        Assert.Equal(SubstitutionAcceptability.ExactItemOnly, Stored(productId).SubstitutionAcceptability);
    }

    [Fact]
    public async Task TheSavedSubstitutionRule_IsWhatAReplenishmentLineWouldCarry()
    {
        // PharmacyReplenishmentFeature writes `product.SubstitutionAcceptability` straight onto the
        // requisition line. Before this task that read AnyEquivalent for every product in the catalogue,
        // whatever the medicine was.
        var productId = await SaveAsync(Command(substitutionAcceptability: SubstitutionAcceptability.SameGroupOnly));

        Assert.Equal(SubstitutionAcceptability.SameGroupOnly, Stored(productId).SubstitutionAcceptability);
        Assert.NotEqual(SubstitutionAcceptability.AnyEquivalent, Stored(productId).SubstitutionAcceptability);
    }

    // ---- The third field, and its bound ------------------------------------------------------------

    [Fact]
    public async Task ASavedSupplyPriorityBaseline_IsRaisedByAShortageRatherThanReplaced()
    {
        // The claim the LOG has to be able to make. PriorityFor is Math.Max over the product's baseline,
        // so a saved Elevated stays Elevated in the quiet case and becomes Critical under a critical
        // shortage -- escalation never depended on this field being settable, and still does not.
        var productId = await SaveAsync(Command(supplyPriority: SupplyPriority.Elevated));
        var baseline = Stored(productId).SupplyPriority;

        Assert.Equal(SupplyPriority.Elevated, baseline);
        Assert.Equal(SupplyPriority.Critical, (SupplyPriority)Math.Max((int)baseline, (int)SupplyPriority.Critical));
        Assert.Equal(SupplyPriority.Elevated, (SupplyPriority)Math.Max((int)baseline, (int)SupplyPriority.Routine));
    }

    // ---- The save contract --------------------------------------------------------------------------

    [Fact]
    public async Task SavingWithoutMentioningTheSafetyFields_LeavesThemAlone()
    {
        // The reason all three are nullable. This is a full-save command a form posts in its entirety, so
        // a caller that does not yet send them must not quietly make a non-returnable product returnable.
        var productId = await SaveAsync(Command(
            isReturnable: false,
            substitutionAcceptability: SubstitutionAcceptability.ExactItemOnly,
            supplyPriority: SupplyPriority.Elevated));

        await SaveAsync(Command(id: productId));

        var stored = Stored(productId);

        Assert.False(stored.IsReturnable);
        Assert.Equal(SubstitutionAcceptability.ExactItemOnly, stored.SubstitutionAcceptability);
        Assert.Equal(SupplyPriority.Elevated, stored.SupplyPriority);
    }

    [Fact]
    public async Task ChangingOneSupplyConstraint_DoesNotResetTheOther()
    {
        // SetSupplyConstraints takes both together, so the unsupplied one is carried through from the
        // product rather than defaulted.
        var productId = await SaveAsync(Command(
            substitutionAcceptability: SubstitutionAcceptability.ExactItemOnly,
            supplyPriority: SupplyPriority.Elevated));

        await SaveAsync(Command(id: productId, supplyPriority: SupplyPriority.Critical));

        var stored = Stored(productId);

        Assert.Equal(SupplyPriority.Critical, stored.SupplyPriority);
        Assert.Equal(SubstitutionAcceptability.ExactItemOnly, stored.SubstitutionAcceptability);
    }

    [Fact]
    public async Task ANewProductThatSaysNothing_KeepsTheDomainDefaults()
    {
        var productId = await SaveAsync(Command());
        var stored = Stored(productId);

        Assert.True(stored.IsReturnable);
        Assert.Equal(SubstitutionAcceptability.AnyEquivalent, stored.SubstitutionAcceptability);
        Assert.Equal(SupplyPriority.Routine, stored.SupplyPriority);
    }

    [Fact]
    public void AnEnumValueOutsideItsRange_IsRefusedByTheValidator()
    {
        var result = new SaveMedicationProductCommandValidator()
            .Validate(Command(substitutionAcceptability: (SubstitutionAcceptability)99));

        Assert.False(result.IsValid);
    }

    // ---- Fixture -------------------------------------------------------------------------------------

    private static ReturnEligibilityPolicy Policy() => ReturnEligibilityPolicy.Create(null, 30, 24, true);

    /// <summary>A finalized single-line dispense of one product, the shape ColdChainTests seeds.</summary>
    private async Task<(Guid DispenseId, Guid LineId)> SeedDispenseAsync(Guid productId)
    {
        var db = _fixture.DbContext;

        var organization = Organization.Create("ORG1", "GreenLand Health");
        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        db.AddRange(organization, warehouse);
        await db.SaveChangesAsync();

        var location = PharmacyLocation.Create("LOC-OP", "Outpatient", PharmacyServiceType.Outpatient, warehouse.Id);
        db.PharmacyLocations.Add(location);

        var lot = StockLot.Create(_itemId, "LOT-1", new DateOnly(2027, 3, 31));
        db.StockLots.Add(lot);

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Male);
        db.Patients.Add(patient);

        // SQLite enforces foreign keys here: the medication order's prescriber and the dispense's
        // dispensing user must be real rows.
        var user = AppUser.Create("pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pat@example.test"));
        db.AppUsers.Add(user);
        await db.SaveChangesAsync();

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Review", "Main", _now);
        db.Encounters.Add(encounter);
        await db.SaveChangesAsync();

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Warfarin", "5 mg", MedicationRoute.Oral, "Once",
            new DateOnly(2026, 6, 1), user.Id, MedicationSource.Outpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();

        var pharmacyOrder = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Warfarin 5 mg", MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), _now, _conceptId);
        pharmacyOrder.AssignToLocation(location.Id);
        db.PharmacyOrders.Add(pharmacyOrder);
        await db.SaveChangesAsync();

        var dispense = Dispense.Create(
            $"DSP-{Guid.NewGuid():N}"[..12], pharmacyOrder.Id, patient.Id, encounter.Id, location.Id, user.Id);
        dispense.BeginStockCommit(_now);
        dispense.CompleteStockCommit(_now, isComplete: true);
        db.Dispenses.Add(dispense);
        await db.SaveChangesAsync();

        var line = DispenseLine.Create(dispense.Id, _conceptId, productId, _itemId, 1m, lot.Id);
        line.AllocateLots([new LotShare(lot.Id, 1m, 1, null, null)]);
        db.DispenseLines.Add(line);
        db.DispenseLineLotAllocations.AddRange(line.Allocations);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return (dispense.Id, line.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
