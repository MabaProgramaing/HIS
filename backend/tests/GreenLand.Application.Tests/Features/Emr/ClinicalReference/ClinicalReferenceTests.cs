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
