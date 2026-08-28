using GreenLand.Application.Features.Hr.Positions.Jobs;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Hr.Positions;

/// <summary>
/// P1 gap-analysis finding: <see cref="PositionStatus.Future"/> previously had no job to ever move a
/// position out of it -- confirmed via grep to have had zero test coverage before this file.
/// </summary>
public sealed class OpenFuturePositionsJobTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero));

    private OpenFuturePositionsJob CreateJob() => new(_fixture.DbContext, _clock, NullLogger<OpenFuturePositionsJob>.Instance);

    private Position SeedFuturePosition(string code, DateOnly effectiveDate)
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create($"JOB-{code}", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create(code, job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.ScheduleForFuture(effectiveDate);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return position;
    }

    [Fact]
    public async Task RunAsync_PositionEffectiveDateInPast_OpensForHiring()
    {
        var position = SeedFuturePosition("POS-DUE", new DateOnly(2026, 2, 1));

        await CreateJob().RunAsync(CancellationToken.None);

        var reloaded = _fixture.DbContext.Positions.Single(p => p.Id == position.Id);
        Assert.Equal(PositionStatus.Vacant, reloaded.Status);
        Assert.Null(reloaded.EffectiveDate);
    }

    [Fact]
    public async Task RunAsync_PositionEffectiveDateToday_OpensForHiring()
    {
        var position = SeedFuturePosition("POS-TODAY", new DateOnly(2026, 3, 1));

        await CreateJob().RunAsync(CancellationToken.None);

        var reloaded = _fixture.DbContext.Positions.Single(p => p.Id == position.Id);
        Assert.Equal(PositionStatus.Vacant, reloaded.Status);
    }

    [Fact]
    public async Task RunAsync_PositionEffectiveDateInFuture_StaysFuture()
    {
        var position = SeedFuturePosition("POS-NOTYET", new DateOnly(2026, 6, 1));

        await CreateJob().RunAsync(CancellationToken.None);

        var reloaded = _fixture.DbContext.Positions.Single(p => p.Id == position.Id);
        Assert.Equal(PositionStatus.Future, reloaded.Status);
        Assert.Equal(new DateOnly(2026, 6, 1), reloaded.EffectiveDate);
    }

    public void Dispose() => _fixture.Dispose();
}
