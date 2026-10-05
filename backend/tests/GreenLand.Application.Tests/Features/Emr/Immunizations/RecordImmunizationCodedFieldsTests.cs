using GreenLand.Application.Features.Emr.Immunizations.Commands.RecordImmunization;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Immunizations;

/// <summary>
/// Dose and injection site are coded (structured-data policy §1/§16): a dose value in a "dose-unit"
/// catalog item, and an "anatomical-site" catalog item. The text columns keep a readable snapshot so the
/// chart and older records read the same, and a catalog item from the wrong catalog is refused.
/// </summary>
public class RecordImmunizationCodedFieldsTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Patient _patient;
    private readonly AppUser _nurse;
    private readonly ClinicalCatalogItem _millilitre;
    private readonly ClinicalCatalogItem _arm;

    public RecordImmunizationCodedFieldsTests()
    {
        _patient = Patient.Create(PersonName.Create("Lina", "Saleh"), new DateOnly(2020, 3, 1), BiologicalSex.Female);
        _nurse = AppUser.Create("nurse.huda", "hash", PersonName.Create("Huda", "Ali"), ContactInfo.Create("huda@example.com"));

        var doseUnits = ClinicalCatalog.Create("dose-unit", "Dose Units", null, null, isSystem: true);
        var sites = ClinicalCatalog.Create("anatomical-site", "Anatomical Sites", null, null, isSystem: true);
        _millilitre = ClinicalCatalogItem.Create(doseUnits.Id, "ML", "mL", null);
        _arm = ClinicalCatalogItem.Create(sites.Id, "ARM", "Arm", null);

        _fixture.DbContext.Patients.Add(_patient);
        _fixture.DbContext.AppUsers.Add(_nurse);
        _fixture.DbContext.ClinicalCatalogs.AddRange(doseUnits, sites);
        _fixture.DbContext.ClinicalCatalogItems.AddRange(_millilitre, _arm);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private RecordImmunizationCommandHandler Handler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = _nurse.Id });

    private RecordImmunizationCommand Command(decimal? doseValue = null, Guid? doseUnitItemId = null, Guid? siteItemId = null) =>
        new(_patient.Id, "MMR", DateTimeOffset.UtcNow, DoseValue: doseValue, DoseUnitItemId: doseUnitItemId, SiteItemId: siteItemId);

    [Fact]
    public async Task CodedDoseAndSite_AreStored_WithAReadableSnapshot()
    {
        var result = await Handler().Handle(Command(0.5m, _millilitre.Id, _arm.Id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(result.IsSuccess);
        var stored = _fixture.DbContext.Immunizations.Single(i => i.Id == result.Value);
        Assert.Equal(0.5m, stored.DoseValue);
        Assert.Equal(_millilitre.Id, stored.DoseUnitItemId);
        Assert.Equal("0.5 mL", stored.Dose);
        Assert.Equal(_arm.Id, stored.SiteItemId);
        Assert.Equal("Arm", stored.Site);
    }

    [Fact]
    public async Task AnItemFromTheWrongCatalog_IsRefused()
    {
        // An anatomical site offered as the dose unit.
        var result = await Handler().Handle(Command(0.5m, _arm.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Empty(_fixture.DbContext.Immunizations.ToList());
    }

    [Fact]
    public void ADoseValueWithoutAUnit_FailsValidation()
    {
        var validation = new RecordImmunizationCommandValidator().Validate(Command(0.5m));

        Assert.False(validation.IsValid);
    }

    public void Dispose() => _fixture.Dispose();
}
