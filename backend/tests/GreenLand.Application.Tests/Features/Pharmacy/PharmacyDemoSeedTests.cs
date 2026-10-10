using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence;
using GreenLand.Persistence.Seed;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The pharmacy demonstration seeder (HIS-131): activity, not reference data.
///
/// <para>
/// Two properties matter and both are asserted here rather than assumed. It must be <b>idempotent</b>
/// -- it runs on every development boot, so a second pass has to change nothing. And it must
/// <b>refuse Production</b>: it writes invented patients, invented controlled-drug movements and an
/// invented recall, none of which may ever reach a live hospital.
/// </para>
///
/// <para>
/// It also must not duplicate reference data. <see cref="PharmacyReferenceSeeder"/> owns the
/// vocabularies; this seeder looks them up and, when they are absent, does nothing rather than
/// inventing a second definition of a governed concept. That is asserted too, because "seeds
/// nothing" and "seeds a duplicate vocabulary" look identical from the outside until you check.
/// </para>
/// </summary>
public class PharmacyDemoSeedTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private ApplicationDbContext Db => _fixture.DbContext;

    [Fact]
    public void WhatThePharmacyDispenses_IsStockFromTheInventoryCatalogue()
    {
        // This seeder used to create four item rows of its own, which gave the hospital two
        // parallel catalogues -- a second Amoxicillin, a second Paracetamol, and a second Morphine
        // whose controlled register described different stock from the inventory ledger under the
        // same name. It now takes its items from InventorySeeder, and this is what stops the two
        // drifting apart again: a code added here that Inventory does not define would silently
        // recreate the split, because the seeder falls back to creating anything it cannot find.
        var unknown = PharmacyDemoSeeder.DispensableItemCodes
            .Where(code => !InventorySeeder.ItemCodes.Contains(code))
            .ToList();

        Assert.Empty(unknown);
    }

    [Fact]
    public void EveryDispensableItem_HasAProduct_AndEveryProduct_HasStock()
    {
        // MedicationProduct refuses to exist without an inventory item -- "a product with no stock
        // item cannot be dispensed" -- and stock nobody has a product for cannot be reached from
        // the pharmacy at all. So the two tables have to name exactly the same items.
        Assert.Equal(
            PharmacyDemoSeeder.DispensableItemCodes.OrderBy(code => code),
            PharmacyDemoSeeder.MedicineItemCodes.OrderBy(code => code));
    }

    [Fact]
    public async Task TheSeeder_RefusesProduction_WhateverTheCallSiteDoes()
    {
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(
            () => PharmacyDemoSeeder.SeedAsync(Db, "Production", CancellationToken.None));

        Assert.Contains("live hospital", refused.Message, StringComparison.OrdinalIgnoreCase);

        // And nothing was written on the way to refusing.
        Assert.Empty(await Db.PharmacyLocations.ToListAsync());
    }

    [Theory]
    [InlineData("production")]
    [InlineData("PRODUCTION")]
    public async Task TheRefusal_IsNotDefeatedByCasing(string environment)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => PharmacyDemoSeeder.SeedAsync(Db, environment, CancellationToken.None));
    }

    [Fact]
    public async Task WithoutTheReferenceVocabularies_ItSeedsNothingRatherThanInventingThem()
    {
        // The reference seeders have not run. A dose form or route invented here would be a second
        // definition of a governed concept, which is the one thing this seeder must never do.
        await PharmacyDemoSeeder.SeedAsync(Db, "Development", CancellationToken.None);

        Assert.Empty(await Db.MedicationConcepts.ToListAsync());
        Assert.Empty(await Db.ClinicalCatalogs.ToListAsync());
        Assert.Empty(await Db.PharmacyLocations.ToListAsync());
    }

    [Fact]
    public async Task ItSeedsABelievableDay_OnceTheVocabulariesAreThere()
    {
        await ReferenceDataAsync();

        await PharmacyDemoSeeder.SeedAsync(Db, "Development", CancellationToken.None);
        Db.ChangeTracker.Clear();

        // The boards this exists to fill: somewhere to dispense from, something on the shelf, a
        // ward list, a kit, a queue and a recall.
        Assert.NotEmpty(await Db.PharmacyLocations.ToListAsync());
        Assert.NotEmpty(await Db.MedicationProducts.ToListAsync());
        Assert.NotEmpty(await Db.StockLots.ToListAsync());
        Assert.NotEmpty(await Db.FloorStockLists.ToListAsync());
        Assert.NotEmpty(await Db.MedicationKits.ToListAsync());
        Assert.NotEmpty(await Db.ProductRecalls.ToListAsync());

        // One controlled medication, so the register has something in it.
        Assert.Contains(await Db.MedicationConcepts.ToListAsync(), c => c.IsControlled);
    }

    [Fact]
    public async Task TheWardList_HasLinesOnIt_NotJustAHeader()
    {
        await ReferenceDataAsync();

        await PharmacyDemoSeeder.SeedAsync(Db, "Development", CancellationToken.None);
        Db.ChangeTracker.Clear();

        var list = await Db.FloorStockLists.Include(l => l.Lines).FirstAsync();

        // The list was created empty for a while, which renders as a header and nothing else -- the
        // same empty board this seeder exists to prevent.
        Assert.NotEmpty(list.Lines);

        // Each line names both halves of the join: the product dispensed and the stock it comes off.
        Assert.All(list.Lines, line => Assert.NotEqual(Guid.Empty, line.MedicationProductId));
        Assert.All(list.Lines, line => Assert.NotEqual(Guid.Empty, line.InventoryItemId));
        Assert.All(list.Lines, line => Assert.True(line.MaxQuantity >= line.ParQuantity));

        // A controlled drug on a ward needs a second pair of eyes to count it, and that follows the
        // concept rather than being typed in per line.
        var products = await Db.MedicationProducts.ToDictionaryAsync(p => p.Id, p => p.MedicationConceptId);
        var controlledConcepts = await Db.MedicationConcepts
            .Where(c => c.IsControlled)
            .Select(c => c.Id)
            .ToListAsync();

        Assert.All(list.Lines, line => Assert.Equal(
            controlledConcepts.Contains(products[line.MedicationProductId]),
            line.RequiresWitness));
    }

    [Fact]
    public async Task TheControlledRegister_CountsEveryControlledMedicine_Separately()
    {
        await ReferenceDataAsync();

        await PharmacyDemoSeeder.SeedAsync(Db, "Development", CancellationToken.None);
        Db.ChangeTracker.Clear();

        var controlledProductIds = await Db.MedicationProducts
            .Where(p => Db.MedicationConcepts.Any(c => c.Id == p.MedicationConceptId && c.IsControlled))
            .Select(p => p.Id)
            .ToListAsync();

        Assert.True(controlledProductIds.Count > 1, "expected more than one controlled medicine to be seeded");

        var registered = await Db.ControlledDrugRegisterEntries
            .Select(e => e.MedicationProductId)
            .Distinct()
            .ToListAsync();

        // The register used to hold only the first controlled drug it found, which cannot show what
        // a register is for: a running balance kept per medicine.
        Assert.Equal(
            controlledProductIds.OrderBy(id => id),
            registered.OrderBy(id => id));
    }

    [Fact]
    public async Task RunningItTwice_ChangesNothingTheSecondTime()
    {
        await ReferenceDataAsync();

        await PharmacyDemoSeeder.SeedAsync(Db, "Development", CancellationToken.None);
        Db.ChangeTracker.Clear();

        var first = await CountsAsync();

        await PharmacyDemoSeeder.SeedAsync(Db, "Development", CancellationToken.None);
        Db.ChangeTracker.Clear();

        var second = await CountsAsync();

        // This runs on every development boot. A second pass that adds a row would double the
        // demo data every restart, which is how a seeder stops being safe to leave switched on.
        Assert.Equal(first, second);
    }

    [Fact]
    public async Task WhenIntakeLeftTheConceptUnresolved_ASecondRunStillQueuesNothing()
    {
        await ReferenceDataAsync();

        await PharmacyDemoSeeder.SeedAsync(Db, "Development", CancellationToken.None);
        Db.ChangeTracker.Clear();

        // What happens in the running application but not here: saving the medication order makes
        // PharmacyOrderIntake pick it up, and intake has only a free-text medicine name to go on,
        // so it leaves MedicationConceptId null. The seeder keyed its guard on that field, so the
        // guard matched nothing however often it ran and every Development boot added another order
        // per demo patient -- 8 of them, on a seeder whose own doc comment promises re-running adds
        // nothing. Only the queue grew, which is why it went unnoticed.
        foreach (var order in await Db.PharmacyOrders.ToListAsync())
            Db.Entry(order).Property(nameof(order.MedicationConceptId)).CurrentValue = null;

        await Db.SaveChangesAsync();
        Db.ChangeTracker.Clear();

        var ordersBefore = await Db.MedicationOrders.CountAsync();
        var queuedBefore = await Db.PharmacyOrders.CountAsync();

        Assert.True(ordersBefore > 0, "the first pass should have queued something to re-check");

        await PharmacyDemoSeeder.SeedAsync(Db, "Development", CancellationToken.None);
        Db.ChangeTracker.Clear();

        Assert.Equal(ordersBefore, await Db.MedicationOrders.CountAsync());
        Assert.Equal(queuedBefore, await Db.PharmacyOrders.CountAsync());
    }

    [Fact]
    public async Task ItLeavesAnExistingRowAlone_RatherThanOverwritingIt()
    {
        await ReferenceDataAsync();

        await PharmacyDemoSeeder.SeedAsync(Db, "Development", CancellationToken.None);
        Db.ChangeTracker.Clear();

        // Somebody renames a demo location, the way a hospital would while trying the module out.
        var location = await Db.PharmacyLocations.FirstAsync(l => l.Code == "PH-DEMO-MAIN");
        location.Update(
            "Renamed By The Hospital", location.NameAr, location.ServiceType, location.WarehouseId,
            location.WarehouseLocationId, location.ResponsiblePharmacistUserId, location.OperatesAroundTheClock,
            location.OpensAt, location.ClosesAt, location.AllowsControlledDrugs, location.AllowsHazardous,
            location.AllowsCompounding, location.FulfillmentPriority);
        await Db.SaveChangesAsync();
        Db.ChangeTracker.Clear();

        await PharmacyDemoSeeder.SeedAsync(Db, "Development", CancellationToken.None);
        Db.ChangeTracker.Clear();

        var after = await Db.PharmacyLocations.FirstAsync(l => l.Code == "PH-DEMO-MAIN");
        Assert.Equal("Renamed By The Hospital", after.NameEn);
    }

    /// <summary>
    /// Everything the demo seeder depends on and refuses to invent, in the order <c>Program.cs</c>
    /// provides it.
    ///
    /// <para>
    /// Three sources, which is the point worth knowing. Dose forms are pharmacy's own. The
    /// <b>route</b> vocabulary is shared clinical data owned by <see cref="ClinicalReferenceSeeder"/>
    /// -- on purpose, so a route means the same thing to the prescriber and to the pharmacist. And
    /// the item category and unit of measure belong to <b>Inventory</b>: in the running application
    /// <c>InventorySeeder</c> has just created them inside the same Development-only block, but it
    /// cannot run here because its replenishment read does not translate on SQLite, so the two rows
    /// it would have provided are created directly.
    /// </para>
    /// </summary>
    private async Task ReferenceDataAsync()
    {
        await ClinicalReferenceSeeder.SeedAsync(Db, CancellationToken.None);
        await PharmacyReferenceSeeder.SeedAsync(Db, CancellationToken.None);

        Db.ItemCategories.Add(ItemCategory.Create("MED", "Medications"));
        Db.UnitsOfMeasure.Add(UnitOfMeasure.Create("EA", "Each"));

        // A user account, which IdentitySeeder provides unconditionally in the application. The
        // demo seeder takes the first one it finds as the prescriber, and skips the queue and the
        // controlled register entirely when there is none -- so without this, two of the boards
        // this seeder exists to fill were never exercised here at all.
        Db.AppUsers.Add(AppUser.Create(
            "demo.prescriber", "hash",
            PersonName.Create("Demo", "Prescriber"),
            ContactInfo.Create("demo.prescriber@test.local")));

        await Db.SaveChangesAsync();
        Db.ChangeTracker.Clear();
    }

    private async Task<(int Locations, int Products, int Lots, int Lists, int Kits, int Orders, int Register, int Recalls, int Patients, int MedicationOrders)> CountsAsync() =>
    (
        await Db.PharmacyLocations.CountAsync(),
        await Db.MedicationProducts.CountAsync(),
        await Db.StockLots.CountAsync(),
        await Db.FloorStockLists.CountAsync(),
        await Db.MedicationKits.CountAsync(),
        await Db.PharmacyOrders.CountAsync(),
        await Db.ControlledDrugRegisterEntries.CountAsync(),
        await Db.ProductRecalls.CountAsync(),
        await Db.Patients.CountAsync(),
        // The queue was the one thing that grew on every run; counting it here keeps it honest.
        await Db.MedicationOrders.CountAsync()
    );

    public void Dispose() => _fixture.Dispose();
}
