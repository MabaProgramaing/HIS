using GreenLand.Application.Features.Emr.Dashboard.Queries.GetEncounterTrend;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Dashboard;

public class GetEncounterTrendQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    public GetEncounterTrendQueryHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var now = DateTimeOffset.UtcNow;

        // Two encounters today (same instant, so the bucket is unambiguous even near midnight),
        // one yesterday, one outside the 7-day window.
        _fixture.DbContext.Encounters.Add(Encounter.Create(patient.Id, EncounterType.Outpatient, "Visit A", "Main Hospital", now));
        _fixture.DbContext.Encounters.Add(Encounter.Create(patient.Id, EncounterType.Outpatient, "Visit B", "Main Hospital", now));
        _fixture.DbContext.Encounters.Add(Encounter.Create(patient.Id, EncounterType.Outpatient, "Visit C", "Main Hospital", now.AddDays(-1)));
        _fixture.DbContext.Encounters.Add(Encounter.Create(patient.Id, EncounterType.Outpatient, "Old visit", "Main Hospital", now.AddDays(-30)));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_BucketsPerDayAndZeroFillsTheWindow()
    {
        var handler = new GetEncounterTrendQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetEncounterTrendQuery(7), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(7, result.Value.Points.Count);
        Assert.Equal(2, result.Value.Points[^1].Count);
        Assert.Equal(3, result.Value.Points.Sum(point => point.Count)); // 2 today + 1 yesterday; the 30-day-old one excluded
    }

    [Fact]
    public async Task Handle_ClampsAnOutOfRangeWindowToTheDefault()
    {
        var handler = new GetEncounterTrendQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetEncounterTrendQuery(0), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(14, result.Value.Points.Count);
    }

    public void Dispose() => _fixture.Dispose();
}
