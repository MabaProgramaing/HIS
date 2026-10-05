using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Pharmacy;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The product list behind every pharmacy product picker. It ordered by a property of the projected
/// DTO, which EF cannot translate through a positional record's constructor, so every list and search
/// threw -- a 500 on each autocomplete that looked up a product.
/// </summary>
public class MedicationProductListTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public async Task ListsAndSearchesProducts_PreferredFirst()
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);
        var concept = MedicationConcept.Create("MORPH-10", "Morphine", catalogs.DoseFormId, catalogs.RouteId);
        // Search also matches the generic name, so the non-match needs a concept of its own.
        var otherConcept = MedicationConcept.Create("PARA-1G", "Paracetamol", catalogs.DoseFormId, catalogs.RouteId);
        db.MedicationConcepts.AddRange(concept, otherConcept);
        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture, "DRUG-1");
        await db.SaveChangesAsync();

        var plain = MedicationProduct.Create(concept.Id, "MOR-A", "Amorph", item.Id, 1m);
        var preferred = MedicationProduct.Create(concept.Id, "MOR-Z", "Zomorph", item.Id, 1m);
        preferred.SetPreferred(true);
        var other = MedicationProduct.Create(otherConcept.Id, "OTH-1", "Unrelated", item.Id, 1m);
        db.MedicationProducts.AddRange(plain, preferred, other);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var handler = new ListMedicationProductsQueryHandler(db);

        var all = await handler.Handle(new ListMedicationProductsQuery(IsActive: true), CancellationToken.None);
        Assert.True(all.IsSuccess);
        Assert.Equal(["Zomorph", "Amorph", "Unrelated"], all.Value.Select(p => p.BrandNameEn));

        var search = await handler.Handle(new ListMedicationProductsQuery(Search: "morph", IsActive: true), CancellationToken.None);
        Assert.True(search.IsSuccess);
        Assert.Equal(["Zomorph", "Amorph"], search.Value.Select(p => p.BrandNameEn));

        var limited = await handler.Handle(new ListMedicationProductsQuery(Limit: 1), CancellationToken.None);
        Assert.Equal(["Zomorph"], limited.Value.Select(p => p.BrandNameEn));
    }

    public void Dispose() => _fixture.Dispose();
}
