using GreenLand.Application.Features.Emr.GrowthCharts;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.GrowthCharts;

/// <summary>
/// Growth references and the chart query (spec §46). What matters: crossing percentiles reject the
/// whole file, a re-import supersedes exactly the series it carries, and a chart with no loaded
/// reference still returns the child's own measurements with the curves honestly absent.
/// </summary>
public class GrowthChartTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Patient _child;
    private readonly AppUser _nurse;

    public GrowthChartTests()
    {
        _child = Patient.Create(
            PersonName.Create("Sara", "Ali"),
            DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-24)),
            BiologicalSex.Female);
        _nurse = AppUser.Create("n.rania", "hash", PersonName.Create("Rania", "Fares"), ContactInfo.Create("rania@example.com"));

        _fixture.DbContext.Patients.Add(_child);
        _fixture.DbContext.AppUsers.Add(_nurse);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task CrossingPercentilesRejectTheWholeFile()
    {
        var handler = new ImportGrowthReferenceCommandHandler(_fixture.DbContext);

        var result = await handler.Handle(new ImportGrowthReferenceCommand("WHO 2006",
            [
                new GrowthReferenceImportRow("Female", "WeightForAge", 0, 2.4m, 2.8m, 3.2m, 3.7m, 4.2m),
                new GrowthReferenceImportRow("Female", "WeightForAge", 1, 5.0m, 4.0m, 3.0m, 2.0m, 1.0m),
            ]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.Applied);
        Assert.Single(result.Value.Errors);

        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(0, await _fixture.DbContext.GrowthReferences.CountAsync());
    }

    [Fact]
    public async Task AReimportSupersedesExactlyTheSeriesItCarries()
    {
        var handler = new ImportGrowthReferenceCommandHandler(_fixture.DbContext);

        await handler.Handle(new ImportGrowthReferenceCommand("WHO 2006",
            [
                new GrowthReferenceImportRow("Female", "WeightForAge", 0, 2.4m, 2.8m, 3.2m, 3.7m, 4.2m),
                new GrowthReferenceImportRow("Female", "HeightForAge", 0, 45.6m, 47.2m, 49.1m, 51.1m, 52.7m),
            ]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await handler.Handle(new ImportGrowthReferenceCommand("National standard 2026",
            [new GrowthReferenceImportRow("Female", "WeightForAge", 0, 2.5m, 2.9m, 3.3m, 3.8m, 4.3m)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var active = await _fixture.DbContext.GrowthReferences.Where(r => r.IsActive).ToListAsync();

        // Weight was superseded; height from the first load is untouched.
        Assert.Equal(2, active.Count);
        Assert.Equal("National standard 2026", active.Single(r => r.Measure == GrowthMeasure.WeightForAge).Source);
        Assert.Equal("WHO 2006", active.Single(r => r.Measure == GrowthMeasure.HeightForAge).Source);
    }

    [Fact]
    public async Task AChartWithNoReferenceStillPlotsTheChildAndSaysTheCurvesAreMissing()
    {
        var encounter = Encounter.Create(_child.Id, EncounterType.Outpatient, "Well-child visit", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _fixture.DbContext.VitalSigns.Add(VitalSigns.Create(
            _child.Id, encounter.Id, _nurse.Id, DateTimeOffset.UtcNow.AddMonths(-1), weightKg: 11.2m));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetGrowthChartQueryHandler(_fixture.DbContext, _clock);

        var result = await handler.Handle(
            new GetGrowthChartQuery(_child.Id, GrowthMeasure.WeightForAge), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Measurements);
        Assert.Equal(11.2m, result.Value.Measurements[0].Value);
        Assert.Empty(result.Value.ReferenceCurves);
        Assert.Null(result.Value.ReferenceSource);
    }

    public void Dispose() => _fixture.Dispose();
}
