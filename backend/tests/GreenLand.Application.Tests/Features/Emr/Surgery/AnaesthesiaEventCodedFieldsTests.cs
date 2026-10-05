using GreenLand.Application.Features.Emr.Surgery.Commands;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Surgery;

/// <summary>
/// A drug on the anaesthesia timeline carries a coded dose ("dose-unit" catalog) and route ("route"
/// catalog), structured-data policy §16, with the text columns kept as the readable snapshot.
/// </summary>
public class AnaesthesiaEventCodedFieldsTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly AnaesthesiaRecord _record;
    private readonly ClinicalCatalogItem _milligram;
    private readonly ClinicalCatalogItem _intravenous;

    public AnaesthesiaEventCodedFieldsTests()
    {
        var patient = Patient.Create(PersonName.Create("Hana", "Yousef"), new DateOnly(1985, 6, 1), BiologicalSex.Female);
        var anaesthetist = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Zaid"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.AppUsers.Add(anaesthetist);
        _fixture.DbContext.SaveChanges();

        var surgeryCase = SurgeryCase.Book(patient.Id, "Appendicectomy", anaesthetist.Id, DateTimeOffset.UtcNow, Laterality.NotApplicable);
        _fixture.DbContext.SurgeryCases.Add(surgeryCase);
        _fixture.DbContext.SaveChanges();

        _record = AnaesthesiaRecord.StartAssessment(surgeryCase.Id, patient.Id, anaesthetist.Id, AnaesthesiaType.General);
        _record.Begin(DateTimeOffset.UtcNow, null);
        _fixture.DbContext.AnaesthesiaRecords.Add(_record);

        var doseUnits = ClinicalCatalog.Create("dose-unit", "Dose Units", null, null, isSystem: true);
        var routes = ClinicalCatalog.Create("route", "Routes", null, null, isSystem: true);
        _milligram = ClinicalCatalogItem.Create(doseUnits.Id, "MG", "mg", null);
        _intravenous = ClinicalCatalogItem.Create(routes.Id, "IV", "Intravenous", null);
        _fixture.DbContext.ClinicalCatalogs.AddRange(doseUnits, routes);
        _fixture.DbContext.ClinicalCatalogItems.AddRange(_milligram, _intravenous);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private LogAnaesthesiaEventCommandHandler Handler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private LogAnaesthesiaEventCommand Command(Guid? doseUnitItemId, Guid? routeItemId) =>
        new(_record.Id, AnaesthesiaEventType.MedicationGiven, DateTimeOffset.UtcNow, "Propofol induction",
            DoseValue: 150m, DoseUnitItemId: doseUnitItemId, RouteItemId: routeItemId);

    [Fact]
    public async Task CodedDoseAndRoute_AreStored_WithAReadableSnapshot()
    {
        var result = await Handler().Handle(Command(_milligram.Id, _intravenous.Id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(result.IsSuccess);
        var stored = _fixture.DbContext.AnaesthesiaEvents.Single(e => e.Id == result.Value);
        Assert.Equal(150m, stored.DoseValue);
        Assert.Equal("150 mg", stored.Dose);
        Assert.Equal(_intravenous.Id, stored.RouteItemId);
        Assert.Equal("Intravenous", stored.Route);
    }

    [Fact]
    public async Task ARouteOfferedAsTheDoseUnit_IsRefused()
    {
        var result = await Handler().Handle(Command(_intravenous.Id, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Empty(_fixture.DbContext.AnaesthesiaEvents.ToList());
    }

    public void Dispose() => _fixture.Dispose();
}
