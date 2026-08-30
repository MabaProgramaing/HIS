using GreenLand.Application.Features.Emr.Vitals;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Vitals;

public class EarlyWarningTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Patient _patient;
    private readonly AppUser _user;
    private readonly Encounter _encounter;

    public EarlyWarningTests()
    {
        _patient = Patient.Create(PersonName.Create("Test", "Ews"), new DateOnly(1980, 6, 1), BiologicalSex.Male);
        _user = AppUser.Create("nurse.lina", "hash", PersonName.Create("Lina", "Saab"), ContactInfo.Create("lina@example.com"));
        _encounter = Encounter.Create(_patient.Id, EncounterType.Inpatient, "Admission", "Main Hospital", DateTimeOffset.UtcNow);

        _fixture.DbContext.Patients.Add(_patient);
        _fixture.DbContext.AppUsers.Add(_user);
        _fixture.DbContext.Encounters.Add(_encounter);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    // Synthetic bands, deliberately NOT a published standard: the mechanism under test, never content.
    private static List<EarlyWarningBand> TestBands() =>
    [
        EarlyWarningBand.Create(EarlyWarningParameter.HeartRate, null, 50m, null, 2, "Test standard"),
        EarlyWarningBand.Create(EarlyWarningParameter.HeartRate, 51m, 100m, null, 0, "Test standard"),
        EarlyWarningBand.Create(EarlyWarningParameter.HeartRate, 101m, null, null, 2, "Test standard"),
        EarlyWarningBand.Create(EarlyWarningParameter.RespiratoryRate, 9m, 20m, null, 0, "Test standard"),
        EarlyWarningBand.Create(EarlyWarningParameter.RespiratoryRate, 21m, null, null, 3, "Test standard"),
        EarlyWarningBand.Create(EarlyWarningParameter.Consciousness, null, null, "Alert", 0, "Test standard"),
        EarlyWarningBand.Create(EarlyWarningParameter.Consciousness, null, null, "Unresponsive", 3, "Test standard"),
    ];

    [Fact]
    public void Calculator_SumsMatchedBands_AndReportsWhatItCouldNotScore()
    {
        var vitals = VitalSigns.Create(
            _patient.Id, _encounter.Id, _user.Id, DateTimeOffset.UtcNow,
            heartRate: 120, respiratoryRate: 24, consciousnessScore: "Unresponsive");

        var result = EarlyWarningCalculator.Compute(vitals, TestBands());

        Assert.Equal(8, result.Total);
        Assert.Equal(3, result.Components.Count);
        Assert.Empty(result.UnscoredParameters);
        Assert.Equal("Test standard", result.Source);
    }

    [Fact]
    public void Calculator_MissingMeasurement_IsReportedNotSilentlyZero()
    {
        var vitals = VitalSigns.Create(
            _patient.Id, _encounter.Id, _user.Id, DateTimeOffset.UtcNow, heartRate: 80);

        var result = EarlyWarningCalculator.Compute(vitals, TestBands());

        Assert.Equal(0, result.Total);
        Assert.Contains(result.UnscoredParameters, p => p.StartsWith("RespiratoryRate"));
        Assert.Contains(result.UnscoredParameters, p => p.StartsWith("Consciousness"));
    }

    [Fact]
    public void Calculator_ValueOutsideEveryBand_IsReportedAsUnscored()
    {
        var vitals = VitalSigns.Create(
            _patient.Id, _encounter.Id, _user.Id, DateTimeOffset.UtcNow, respiratoryRate: 5);

        var result = EarlyWarningCalculator.Compute(vitals, TestBands());

        Assert.Contains(result.UnscoredParameters, p => p.Contains("no band covers"));
    }

    [Fact]
    public async Task Import_OneBadRow_RejectsTheWholeFile()
    {
        var handler = new ImportEarlyWarningBandsCommandHandler(_fixture.DbContext);

        var result = await handler.Handle(new ImportEarlyWarningBandsCommand("NEWS2", [
            new EarlyWarningBandImportRow("HeartRate", 51, 100, null, 0),
            new EarlyWarningBandImportRow("BloodPressureishTypo", 0, 90, null, 3),
        ]), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Contains("unknown parameter", result.FirstError.Message);
        Assert.Empty(_fixture.DbContext.EarlyWarningBands.ToList());
    }

    [Fact]
    public async Task Import_SupersedesThePreviousStandardEntirely()
    {
        var handler = new ImportEarlyWarningBandsCommandHandler(_fixture.DbContext);

        var first = await handler.Handle(new ImportEarlyWarningBandsCommand("Standard v1", [
            new EarlyWarningBandImportRow("HeartRate", 51, 100, null, 0),
        ]), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await handler.Handle(new ImportEarlyWarningBandsCommand("Standard v2", [
            new EarlyWarningBandImportRow("HeartRate", 40, 110, null, 0),
            new EarlyWarningBandImportRow("Consciousness", null, null, "Alert", 0),
        ]), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);

        var active = _fixture.DbContext.EarlyWarningBands.Where(b => b.IsActive).ToList();
        Assert.Equal(2, active.Count);
        Assert.All(active, b => Assert.Equal("Standard v2", b.Source));
    }

    [Fact]
    public async Task Trend_WithNoStandardLoaded_IsHonestlyEmpty()
    {
        _fixture.DbContext.VitalSigns.Add(VitalSigns.Create(
            _patient.Id, _encounter.Id, _user.Id, DateTimeOffset.UtcNow, heartRate: 80));
        await _fixture.DbContext.SaveChangesAsync();

        var result = await new GetPatientEarlyWarningTrendQueryHandler(_fixture.DbContext)
            .Handle(new GetPatientEarlyWarningTrendQuery(_patient.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task Trend_ScoresEachVitalsSet_NewestFirst()
    {
        var importHandler = new ImportEarlyWarningBandsCommandHandler(_fixture.DbContext);
        await importHandler.Handle(new ImportEarlyWarningBandsCommand("Test standard", [
            new EarlyWarningBandImportRow("HeartRate", null, 100, null, 0),
            new EarlyWarningBandImportRow("HeartRate", 101, null, null, 2),
        ]), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        _fixture.DbContext.VitalSigns.AddRange(
            VitalSigns.Create(_patient.Id, _encounter.Id, _user.Id, DateTimeOffset.UtcNow.AddHours(-2), heartRate: 80),
            VitalSigns.Create(_patient.Id, _encounter.Id, _user.Id, DateTimeOffset.UtcNow, heartRate: 130));
        await _fixture.DbContext.SaveChangesAsync();

        var result = await new GetPatientEarlyWarningTrendQueryHandler(_fixture.DbContext)
            .Handle(new GetPatientEarlyWarningTrendQuery(_patient.Id), CancellationToken.None);

        Assert.Equal(2, result.Value.Count);
        Assert.Equal(2, result.Value[0].Result.Total);
        Assert.Equal(0, result.Value[1].Result.Total);
    }

    public void Dispose() => _fixture.Dispose();
}
