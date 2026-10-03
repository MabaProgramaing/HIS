using GreenLand.Application.Features.Emr.ClinicalReference.Admin;
using GreenLand.Application.Features.Emr.ClinicalReference.Queries.SearchClinicalLookup;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Persistence.Seed;

namespace GreenLand.Application.Tests.Features.Emr.ClinicalReference;

public class ClinicalReferenceTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    public ClinicalReferenceTests()
    {
        ClinicalReferenceSeeder.SeedAsync(_fixture.DbContext).GetAwaiter().GetResult();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task CatalogLookup_SearchesNamesArabicAndSynonyms()
    {
        var handler = new SearchClinicalCatalogItemsQueryHandler(_fixture.DbContext, _clock);

        var byEnglish = await handler.Handle(
            new SearchClinicalCatalogItemsQuery("allergen", "penic", 20), CancellationToken.None);
        Assert.True(byEnglish.IsSuccess);
        Assert.Contains(byEnglish.Value, i => i.NameEn == "Penicillin");

        var byArabic = await handler.Handle(
            new SearchClinicalCatalogItemsQuery("allergen", "بنسلين", 20), CancellationToken.None);
        Assert.True(byArabic.IsSuccess);
        Assert.Contains(byArabic.Value, i => i.NameEn == "Penicillin");
    }

    [Fact]
    public async Task VisitReasonLookup_ReturnsOnlyTheChosenDepartmentsReasons()
    {
        var handler = new SearchClinicalCatalogItemsQueryHandler(_fixture.DbContext, _clock);

        var physio = await handler.Handle(
            new SearchClinicalCatalogItemsQuery("visit-reason", null, 50, "PHYSIO"), CancellationToken.None);

        Assert.True(physio.IsSuccess);
        Assert.NotEmpty(physio.Value);
        Assert.All(physio.Value, i => Assert.StartsWith("PHYSIO-", i.Code));

        // The department groups themselves are parents, never offered as a reason.
        Assert.DoesNotContain(physio.Value, i => i.Code == "PHYSIO");

        // Another department's reasons must not leak in -- picking one would file the visit under a
        // reason its department never sees.
        Assert.DoesNotContain(physio.Value, i => i.Code.StartsWith("OBGYN-", StringComparison.Ordinal));
    }

    [Fact]
    public async Task VisitReasonLookup_WithoutAParentReturnsTheWholeCatalog()
    {
        var handler = new SearchClinicalCatalogItemsQueryHandler(_fixture.DbContext, _clock);

        var all = await handler.Handle(
            new SearchClinicalCatalogItemsQuery("visit-reason", null, 50), CancellationToken.None);

        Assert.True(all.IsSuccess);
        Assert.Contains(all.Value, i => i.Code == "PHYSIO");
    }

    [Fact]
    public async Task VisitReasonLookup_UnknownParentReturnsNothingRatherThanEverything()
    {
        // Silently widening to the whole catalog is how a reason from another department gets
        // recorded, so an unrecognised department has to narrow to nothing.
        var handler = new SearchClinicalCatalogItemsQueryHandler(_fixture.DbContext, _clock);

        var result = await handler.Handle(
            new SearchClinicalCatalogItemsQuery("visit-reason", null, 50, "NOT_A_DEPARTMENT"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task VisitReasonSeed_CoversEveryDepartment()
    {
        // The parent codes are the join to the "department" catalog; a department with no reasons
        // would leave its New Visit screen with an empty required field.
        var departmentCatalogId = _fixture.DbContext.ClinicalCatalogs.First(c => c.Code == "department").Id;
        var departmentCodes = _fixture.DbContext.ClinicalCatalogItems
            .Where(i => i.CatalogId == departmentCatalogId)
            .Select(i => i.Code)
            .ToList();

        var reasonCatalogId = _fixture.DbContext.ClinicalCatalogs.First(c => c.Code == "visit-reason").Id;
        var reasonGroupCodes = _fixture.DbContext.ClinicalCatalogItems
            .Where(i => i.CatalogId == reasonCatalogId && i.ParentId == null)
            .Select(i => i.Code)
            .ToList();

        Assert.All(departmentCodes, code => Assert.Contains(code, reasonGroupCodes));
    }

    [Fact]
    public async Task CatalogLookup_ExcludesInactiveItems()
    {
        var item = _fixture.DbContext.ClinicalCatalogItems.First(i => i.Code == "PENICILLIN");
        item.Deactivate();
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new SearchClinicalCatalogItemsQueryHandler(_fixture.DbContext, _clock);
        var result = await handler.Handle(
            new SearchClinicalCatalogItemsQuery("allergen", "penicillin", 20), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.DoesNotContain(result.Value, i => i.Code == "PENICILLIN");
    }

    [Fact]
    public async Task MedicationLookup_FindsByGenericName()
    {
        var handler = new SearchMedicationDefinitionsQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(
            new SearchMedicationDefinitionsQuery("metform", 20), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains(result.Value, i => i.NameEn.StartsWith("Metformin"));
    }

    [Fact]
    public async Task DiagnosisLookup_FindsByIcdCode()
    {
        var handler = new SearchDiagnosisDefinitionsQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(
            new SearchDiagnosisDefinitionsQuery("E11", 20), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains(result.Value, i => i.NameEn.Contains("Type 2 diabetes"));
    }

    [Fact]
    public async Task CreateCatalogItem_RejectsDuplicateNameCaseInsensitively()
    {
        var catalogId = _fixture.DbContext.ClinicalCatalogs.First(c => c.Code == "allergen").Id;
        var handler = new CreateClinicalCatalogItemCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var result = await handler.Handle(
            new CreateClinicalCatalogItemCommand(
                catalogId, "PENICILLIN2", "penicillin", null, null, null, null, null, null, null, 0),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ClinicalCatalogItem.DuplicateName", result.FirstError.Code);
    }

    [Fact]
    public async Task Seeder_IsIdempotent()
    {
        var countBefore = _fixture.DbContext.ClinicalCatalogItems.Count();
        await ClinicalReferenceSeeder.SeedAsync(_fixture.DbContext);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(countBefore, _fixture.DbContext.ClinicalCatalogItems.Count());
    }

    [Fact]
    public async Task Seeder_ShipsPalestinianCities_AndRetiresUntouchedLegacyOnes()
    {
        var db = _fixture.DbContext;
        var cityCatalogId = db.ClinicalCatalogs.Single(c => c.Code == "city").Id;
        var untouched = ClinicalCatalogItem.Create(cityCatalogId, "AMMAN", "Amman", "عمّان", displayOrder: 10);
        var curated = ClinicalCatalogItem.Create(cityCatalogId, "IRBID", "Irbid", "إربد", displayOrder: 30);
        curated.UpdatedAt = DateTimeOffset.UtcNow;
        db.ClinicalCatalogItems.AddRange(untouched, curated);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await ClinicalReferenceSeeder.SeedAsync(db);
        db.ChangeTracker.Clear();

        var cities = db.ClinicalCatalogItems.Where(i => i.CatalogId == cityCatalogId).ToList();
        Assert.Contains(cities, i => i.Code == "JERUSALEM" && i.NameAr == "القدس" && i.IsActive);
        Assert.Contains(cities, i => i.Code == "GAZA" && i.IsActive);
        Assert.False(cities.Single(i => i.Code == "AMMAN").IsActive);
        // An administrator-curated row is the hospital's decision, not the seeder's.
        Assert.True(cities.Single(i => i.Code == "IRBID").IsActive);
    }

    [Fact]
    public async Task RadiologyLookup_FiltersByModality()
    {
        var handler = new SearchRadiologyStudyDefinitionsQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(
            new SearchRadiologyStudyDefinitionsQuery(null, "CT", 50), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotEmpty(result.Value);
        Assert.All(result.Value, i => Assert.StartsWith("CT", i.Code));
    }

    public void Dispose() => _fixture.Dispose();
}
