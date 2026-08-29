using GreenLand.Application.Features.Hr.OrgUnits.Jobs;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Hr.OrgUnits;

/// <summary>
/// P1 gap-analysis finding: org-structure effective dating's future-dating half. First test coverage
/// this job has ever had.
/// </summary>
public sealed class ApplyScheduledOrgUnitMovesJobTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 3, 15, 0, 0, 0, TimeSpan.Zero));
    private readonly Guid _facilityId;

    public ApplyScheduledOrgUnitMovesJobTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        _fixture.DbContext.AddRange(organization, facility);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
    }

    private ApplyScheduledOrgUnitMovesJob CreateJob() => new(_fixture.DbContext, _clock, NullLogger<ApplyScheduledOrgUnitMovesJob>.Instance);

    private OrgUnit SeedOrgUnit(string code, Guid? parentId = null)
    {
        var unit = OrgUnit.Create(_facilityId, code, code, OrgUnitType.Department, parentId);
        _fixture.DbContext.OrgUnits.Add(unit);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return unit;
    }

    private void SeedHistory(Guid orgUnitId, Guid? parentId, DateOnly effectiveFrom)
    {
        _fixture.DbContext.OrgUnitParentHistories.Add(OrgUnitParentHistory.Create(orgUnitId, parentId, effectiveFrom));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task RunAsync_ScheduledMoveDateHasArrived_AppliesIt()
    {
        var parent = SeedOrgUnit("OU-PARENT");
        var child = SeedOrgUnit("OU-CHILD");
        SeedHistory(child.Id, parent.Id, new DateOnly(2026, 3, 1)); // in the past relative to the clock

        await CreateJob().RunAsync(CancellationToken.None);

        var reloaded = _fixture.DbContext.OrgUnits.Single(u => u.Id == child.Id);
        Assert.Equal(parent.Id, reloaded.ParentId);
    }

    [Fact]
    public async Task RunAsync_ScheduledMoveDateNotYetArrived_DoesNotApplyIt()
    {
        var parent = SeedOrgUnit("OU-PARENT2");
        var child = SeedOrgUnit("OU-CHILD2");
        var originalParentId = child.ParentId;
        SeedHistory(child.Id, parent.Id, new DateOnly(2026, 6, 1)); // in the future relative to the clock

        await CreateJob().RunAsync(CancellationToken.None);

        var reloaded = _fixture.DbContext.OrgUnits.Single(u => u.Id == child.Id);
        Assert.Equal(originalParentId, reloaded.ParentId);
    }

    [Fact]
    public async Task RunAsync_AlreadyApplied_IsIdempotentAndDoesNothing()
    {
        var parent = SeedOrgUnit("OU-PARENT3");
        var child = SeedOrgUnit("OU-CHILD3", parent.Id); // already has this parent live
        SeedHistory(child.Id, parent.Id, new DateOnly(2026, 3, 1));

        await CreateJob().RunAsync(CancellationToken.None);

        var reloaded = _fixture.DbContext.OrgUnits.Single(u => u.Id == child.Id);
        Assert.Equal(parent.Id, reloaded.ParentId);
    }

    [Fact]
    public async Task RunAsync_ScheduledMoveWouldCreateACycle_RefusesToApplyIt()
    {
        var a = SeedOrgUnit("OU-A");
        var b = SeedOrgUnit("OU-B", a.Id); // B currently reports to A

        // A schedule was made (however it happened) for A to report to B -- now a cycle. The job must
        // refuse to corrupt the tree even though the row is due.
        SeedHistory(a.Id, b.Id, new DateOnly(2026, 3, 1));

        await CreateJob().RunAsync(CancellationToken.None);

        var reloadedA = _fixture.DbContext.OrgUnits.Single(u => u.Id == a.Id);
        Assert.Null(reloadedA.ParentId); // untouched
    }

    public void Dispose() => _fixture.Dispose();
}
