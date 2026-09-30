using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Pharmacy.Kits;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// HIS-079 (spec §38, §14): assembling a cart really issues its contents out of pharmacy stock, lot
/// by lot, so a sealed trolley is traceable rather than a hole in the ledger. Opening it is recorded;
/// the post-case count must account for every unit that went in; what came back goes back on the
/// shelf and what was used stays issued and reaches the controlled register against the patient. A
/// kit holding controlled stock cannot be counted by one person alone.
/// </summary>
public class MedicationKitTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private InventoryStockGateway Gateway() =>
        new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

    private SaveKitTemplateCommandHandler SaveTemplate() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private AssembleKitCommandHandler Assemble() =>
        new(_fixture.DbContext, Gateway(), _fixture.UnitOfWork, _currentUser, _clock);

    private BreakKitSealCommandHandler BreakSeal() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock);

    private ReconcileKitCommandHandler Reconcile() =>
        new(
            _fixture.DbContext,
            Gateway(),
            new ControlledDrugRegistrar(_fixture.DbContext),
            _fixture.UnitOfWork,
            _currentUser,
            _clock,
            NullLogger<ReconcileKitCommandHandler>.Instance);

    private KitInstancesQueryHandler Board() => new(_fixture.DbContext, _clock);

    [Fact]
    public async Task AssemblingAKit_IssuesItsContentsOutOfStock_FefoAndLotExplicit()
    {
        var world = await BuildWorldAsync();

        var result = await Assemble().Handle(
            new AssembleKitCommand(world.TemplateId, "CART-1", "SEAL-001", WardId: world.WardId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var kit = await _fixture.DbContext.MedicationKits.AsNoTracking()
            .Include(k => k.Components)
            .SingleAsync(k => k.Id == result.Value);

        Assert.Equal(MedicationKitStatus.Sealed, kit.Status);
        Assert.Equal("SEAL-001", kit.SealNumber);
        Assert.Equal(1, kit.CycleCount);

        // The template wants 6; the August lot only has 4, so FEFO splits across two lots.
        var components = kit.Components.OrderBy(c => c.ExpiryDate).ToList();

        Assert.Equal(2, components.Count);
        Assert.Equal(world.SoonLotId, components[0].StockLotId);
        Assert.Equal(4m, components[0].Quantity);
        Assert.Equal(world.LaterLotId, components[1].StockLotId);
        Assert.Equal(2m, components[1].Quantity);
        Assert.All(components, c => Assert.NotNull(c.InventoryTransactionId));
        Assert.Equal(new DateOnly(2026, 8, 31), kit.EarliestComponentExpiry);

        // The stock really left the shelf: 4 + 50 were dispensable, 6 are now in the cart.
        var available = await _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == world.ItemId && b.StockStatus == StockStatus.Available)
            .SumAsync(b => b.QuantityOnHand);

        Assert.Equal(48m, available);
    }

    [Fact]
    public async Task AKitTheePharmacyCannotComplete_IsNotSealedWithAGap()
    {
        var world = await BuildWorldAsync(soonLotQuantity: 1m, laterLotQuantity: 2m);

        var result = await Assemble().Handle(
            new AssembleKitCommand(world.TemplateId, "CART-1", "SEAL-001"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Kit.InsufficientStock", result.FirstError.Code);
    }

    [Fact]
    public async Task BreakingTheSeal_RecordsWhoOpenedItAndForWhom()
    {
        var world = await BuildWorldAsync();
        var kitId = await AssembleAsync(world);

        var result = await BreakSeal().Handle(
            new BreakKitSealCommand(kitId, world.PatientId, world.EncounterId, "CASE-4471", "Cardiac arrest"),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var kit = await _fixture.DbContext.MedicationKits.AsNoTracking().SingleAsync();

        Assert.Equal(MedicationKitStatus.InUse, kit.Status);
        Assert.Null(kit.SealNumber);
        Assert.Equal(_currentUser.UserId, kit.SealBrokenByUserId);
        Assert.Equal(world.PatientId, kit.PatientId);
        Assert.Equal("CASE-4471", kit.ProcedureReference);
    }

    [Fact]
    public async Task Reconciling_ReturnsWhatCameBack_KeepsWhatWasUsedIssued_AndPostsTheControlledEntry()
    {
        var world = await BuildWorldAsync(isControlled: true);
        var kitId = await AssembleAsync(world);

        await BreakSeal().Handle(new BreakKitSealCommand(kitId, world.PatientId, world.EncounterId, "CASE-1"), CancellationToken.None);

        var components = await _fixture.DbContext.MedicationKitComponents.AsNoTracking()
            .Where(c => c.KitInstanceId == kitId)
            .OrderBy(c => c.ExpiryDate)
            .ToListAsync();

        // 4 from the August lot: 1 used, 3 back. The December lot's 2 came back untouched.
        var result = await Reconcile().Handle(
            new ReconcileKitCommand(
                kitId,
                [
                    new KitComponentOutcomeInput(components[0].Id, 1m, 3m),
                    new KitComponentOutcomeInput(components[1].Id, 0m, 2m),
                ],
                world.WitnessUserId),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var kit = await _fixture.DbContext.MedicationKits.AsNoTracking()
            .Include(k => k.Components)
            .SingleAsync();

        Assert.Equal(MedicationKitStatus.Reconciled, kit.Status);
        Assert.Equal(world.WitnessUserId, kit.ReconciliationWitnessUserId);
        // Everything left the kit, so nothing is carried into the next cycle.
        Assert.Empty(kit.Components);

        // 48 on the shelf after assembly, plus the 5 that came back.
        var available = await _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == world.ItemId && b.StockStatus == StockStatus.Available)
            .SumAsync(b => b.QuantityOnHand);

        Assert.Equal(53m, available);

        var entries = await _fixture.DbContext.ControlledDrugRegisterEntries.AsNoTracking().ToListAsync();
        var entry = Assert.Single(entries);

        Assert.Equal(ControlledRegisterEntryType.IssueToPatient, entry.EntryType);
        Assert.Equal(1m, entry.Quantity);
        Assert.Equal(world.PatientId, entry.PatientId);
        Assert.Equal(world.WitnessUserId, entry.WitnessUserId);

        // An emptied kit refills from scratch and seals again as the next cycle.
        _fixture.DbContext.ChangeTracker.Clear();

        var refill = await Assemble().Handle(
            new AssembleKitCommand(world.TemplateId, "CART-1", "SEAL-002", kitId), CancellationToken.None);

        Assert.True(refill.IsSuccess, refill.IsFailure ? refill.FirstError.Message : null);

        var resealed = await _fixture.DbContext.MedicationKits.AsNoTracking()
            .Include(k => k.Components)
            .SingleAsync();

        Assert.Equal(MedicationKitStatus.Sealed, resealed.Status);
        Assert.Equal("SEAL-002", resealed.SealNumber);
        Assert.Equal(2, resealed.CycleCount);
        Assert.Equal(6m, resealed.Components.Sum(c => c.Quantity));
    }

    [Fact]
    public async Task AControlledKit_CannotBeCountedByOnePersonAlone()
    {
        var world = await BuildWorldAsync(isControlled: true);
        var kitId = await AssembleAsync(world);

        await BreakSeal().Handle(new BreakKitSealCommand(kitId), CancellationToken.None);

        var components = await _fixture.DbContext.MedicationKitComponents.AsNoTracking()
            .Where(c => c.KitInstanceId == kitId)
            .ToListAsync();

        var outcomes = components.Select(c => new KitComponentOutcomeInput(c.Id, 0m, c.Quantity)).ToList();

        var alone = await Reconcile().Handle(new ReconcileKitCommand(kitId, outcomes), CancellationToken.None);

        Assert.True(alone.IsFailure);
        Assert.Equal("Kit.ReconciliationRefused", alone.FirstError.Code);

        var selfWitnessed = await Reconcile().Handle(
            new ReconcileKitCommand(kitId, outcomes, _currentUser.UserId), CancellationToken.None);

        Assert.True(selfWitnessed.IsFailure);

        var witnessed = await Reconcile().Handle(
            new ReconcileKitCommand(kitId, outcomes, world.WitnessUserId), CancellationToken.None);

        Assert.True(witnessed.IsSuccess, witnessed.IsFailure ? witnessed.FirstError.Message : null);
    }

    [Fact]
    public async Task ACountThatDoesNotAddUp_IsRefused()
    {
        var world = await BuildWorldAsync();
        var kitId = await AssembleAsync(world);

        await BreakSeal().Handle(new BreakKitSealCommand(kitId), CancellationToken.None);

        var component = await _fixture.DbContext.MedicationKitComponents.AsNoTracking()
            .Where(c => c.KitInstanceId == kitId)
            .OrderBy(c => c.ExpiryDate)
            .FirstAsync();

        // 4 went in; claiming 3 used and 3 returned accounts for 6.
        var result = await Reconcile().Handle(
            new ReconcileKitCommand(kitId, [new KitComponentOutcomeInput(component.Id, 3m, 3m)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Kit.ReconciliationRefused", result.FirstError.Code);
    }

    [Fact]
    public async Task WhatStaysInTheKit_IsCarriedIntoTheNextCycle_AndOnlyTheGapIsReissued()
    {
        var world = await BuildWorldAsync();
        var kitId = await AssembleAsync(world);

        await BreakSeal().Handle(new BreakKitSealCommand(kitId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var components = await _fixture.DbContext.MedicationKitComponents.AsNoTracking()
            .Where(c => c.KitInstanceId == kitId)
            .OrderBy(c => c.ExpiryDate)
            .ToListAsync();

        // One unit used out of the August lot; everything else stays in the cart.
        await Reconcile().Handle(
            new ReconcileKitCommand(kitId, [new KitComponentOutcomeInput(components[0].Id, 1m, 0m)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var afterUse = await _fixture.DbContext.MedicationKits.AsNoTracking()
            .Include(k => k.Components)
            .SingleAsync();

        Assert.Equal(5m, afterUse.Components.Sum(c => c.Quantity));

        // Each command gets its own DbContext in production; the shared fixture one would otherwise
        // refill from entities whose RowVersion the audit interceptor has already rotated.
        _fixture.DbContext.ChangeTracker.Clear();

        var refill = await Assemble().Handle(
            new AssembleKitCommand(world.TemplateId, "CART-1", "SEAL-002", kitId), CancellationToken.None);

        Assert.True(refill.IsSuccess, refill.IsFailure ? refill.FirstError.Message : null);

        var resealed = await _fixture.DbContext.MedicationKits.AsNoTracking()
            .Include(k => k.Components)
            .SingleAsync();

        Assert.Equal(MedicationKitStatus.Sealed, resealed.Status);
        Assert.Equal("SEAL-002", resealed.SealNumber);
        Assert.Equal(2, resealed.CycleCount);
        Assert.Equal(6m, resealed.Components.Sum(c => c.Quantity));
    }

    [Fact]
    public async Task TheBoard_FlagsAKitWhoseContentsExpireInsideTheWarningWindow()
    {
        var world = await BuildWorldAsync();
        await AssembleAsync(world);

        // The August lot is 91 days out, inside the template's 120-day window.
        var result = await Board().Handle(new KitInstancesQuery(ExpiringOnly: true), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var kit = Assert.Single(result.Value);

        Assert.True(kit.IsExpiringSoon);
        Assert.Equal(new DateOnly(2026, 8, 31), kit.EarliestComponentExpiry);
        Assert.Equal(2, kit.Components.Count);
    }

    private sealed record World(
        Guid TemplateId,
        Guid PharmacyLocationId,
        Guid WarehouseId,
        Guid WardId,
        Guid ProductId,
        Guid ItemId,
        Guid SoonLotId,
        Guid LaterLotId,
        Guid PatientId,
        Guid EncounterId,
        Guid WitnessUserId);

    private async Task<Guid> AssembleAsync(World world)
    {
        var result = await Assemble().Handle(
            new AssembleKitCommand(world.TemplateId, "CART-1", "SEAL-001", WardId: world.WardId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    /// <summary>
    /// One pharmacy, one ward, one template wanting 6 of a product. The pharmacy holds 4 of a lot
    /// expiring in August and 50 of one expiring in December, so a FEFO fill has to split.
    /// </summary>
    private async Task<World> BuildWorldAsync(
        decimal soonLotQuantity = 10m,
        decimal laterLotQuantity = 50m,
        bool isControlled = false)
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create("pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        var witness = AppUser.Create("witness", "hash", PersonName.Create("Wes", "Witness"), ContactInfo.Create("witness@example.test"));
        db.AppUsers.AddRange(pharmacist, witness);
        await db.SaveChangesAsync();

        _currentUser.UserId = pharmacist.Id;

        var ward = Ward.Create("W1", "Medical ward");
        db.Wards.Add(ward);

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        db.Patients.Add(patient);
        await db.SaveChangesAsync();

        var encounter = Encounter.Create(patient.Id, EncounterType.Inpatient, "Admission", "Ward", _clock.UtcNow, providerId: pharmacist.Id);
        db.Encounters.Add(encounter);

        var warehouse = Warehouse.Create("PH-A", "Main pharmacy");
        db.Warehouses.Add(warehouse);

        var category = ItemCategory.Create("PHARM", "Pharmaceuticals");
        var ampoule = UnitOfMeasure.Create("AMP", "Ampoule");
        db.ItemCategories.Add(category);
        db.UnitsOfMeasure.Add(ampoule);
        await db.SaveChangesAsync();

        var pharmacyLocation = PharmacyLocation.Create("LOC-A", "Main pharmacy", PharmacyServiceType.Inpatient, warehouse.Id);
        db.PharmacyLocations.Add(pharmacyLocation);

        var concept = MedicationConcept.Create("ADREN-1", "Adrenaline 1 mg", catalogs.DoseFormId, catalogs.RouteId);

        if (isControlled)
        {
            concept.Update(
                "Adrenaline 1 mg", null, catalogs.DoseFormId, catalogs.RouteId, "1 mg",
                null, null, null, null,
                isControlled: true, controlledCategoryItemId: catalogs.ControlledCategoryId,
                isHighAlert: false, lasaGroupItemId: null,
                antimicrobialLevel: AntimicrobialRestrictionLevel.NotAntimicrobial, isHazardous: false,
                requiresRefrigeration: false, storageConditionItemId: null,
                isPediatricApplicable: false, isNeonatalApplicable: false, pregnancyCategoryItemId: null,
                requiresRenalAdjustment: false, requiresHepaticAdjustment: false, dosingNotes: null,
                medicationDefinitionId: null, standardCode: null, codingSystem: null,
                effectiveFrom: null, effectiveTo: null);
        }

        db.MedicationConcepts.Add(concept);

        var item = Item.Create("DRUG-1", "Adrenaline 1 mg ampoule", category.Id, ampoule.Id, type: ItemType.Drug);
        db.Items.Add(item);
        await db.SaveChangesAsync();

        var product = MedicationProduct.Create(
            concept.Id, "ADREN-A", "Adrenaline", item.Id, 1m, dispensingUnitOfMeasureId: ampoule.Id, isPreferred: true);
        db.MedicationProducts.Add(product);

        var soonLot = StockLot.Create(item.Id, "LOT-AUG", new DateOnly(2026, 8, 31));
        var laterLot = StockLot.Create(item.Id, "LOT-DEC", new DateOnly(2026, 12, 31));
        db.StockLots.AddRange(soonLot, laterLot);
        await db.SaveChangesAsync();

        // Only 4 of the August lot are dispensable; the rest of the shelf is the December lot.
        db.StockBalances.Add(StockBalance.Create(item.Id, warehouse.Id, null, soonLot.Id, StockStatus.Available, Math.Min(soonLotQuantity, 4m)));
        db.StockBalances.Add(StockBalance.Create(item.Id, warehouse.Id, null, laterLot.Id, StockStatus.Available, laterLotQuantity));
        await db.SaveChangesAsync();

        var template = await SaveTemplate().Handle(
            new SaveKitTemplateCommand(
                null, "CRASH", "Crash cart", null, MedicationKitKind.EmergencyCart, pharmacyLocation.Id,
                ExpiryWarningDays: 120, [new KitTemplateLineInput(product.Id, 6m)]),
            CancellationToken.None);

        Assert.True(template.IsSuccess, template.IsFailure ? template.FirstError.Message : null);

        db.ChangeTracker.Clear();

        return new World(
            template.Value, pharmacyLocation.Id, warehouse.Id, ward.Id, product.Id, item.Id,
            soonLot.Id, laterLot.Id, patient.Id, encounter.Id, witness.Id);
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }
}
