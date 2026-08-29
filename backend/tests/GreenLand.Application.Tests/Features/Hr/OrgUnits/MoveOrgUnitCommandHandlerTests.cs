using GreenLand.Application.Features.Hr.OrgUnits.Commands.MoveOrgUnit;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.OrgUnits;

/// <summary>
/// P1 gap-analysis finding: no org-structure-level effective dating existed at all. First test coverage
/// this handler has ever had.
/// </summary>
public sealed class MoveOrgUnitCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _facilityId;

    public MoveOrgUnitCommandHandlerTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        _fixture.DbContext.AddRange(organization, facility);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
    }

    private MoveOrgUnitCommandHandler CreateHandler(DateTimeOffset? now = null) =>
        new(_fixture.UnitOfWork, _fixture.DbContext, new MutableDateTimeProvider(now ?? new DateTimeOffset(2026, 3, 15, 0, 0, 0, TimeSpan.Zero)));

    private OrgUnit SeedOrgUnit(string code, Guid? parentId = null)
    {
        var unit = OrgUnit.Create(_facilityId, code, code, OrgUnitType.Department, parentId);
        _fixture.DbContext.OrgUnits.Add(unit);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return unit;
    }

    [Fact]
    public async Task Handle_NoEffectiveDate_MovesImmediatelyAndRecordsHistory()
    {
        var parent = SeedOrgUnit("OU-PARENT");
        var child = SeedOrgUnit("OU-CHILD");

        var result = await CreateHandler().Handle(new MoveOrgUnitCommand(child.Id, parent.Id), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var reloaded = _fixture.DbContext.OrgUnits.Single(u => u.Id == child.Id);
        Assert.Equal(parent.Id, reloaded.ParentId);

        var history = Assert.Single(_fixture.DbContext.OrgUnitParentHistories.Where(h => h.OrgUnitId == child.Id));
        Assert.Equal(parent.Id, history.ParentId);
        Assert.Equal(new DateOnly(2026, 3, 15), history.EffectiveFrom);
    }

    [Fact]
    public async Task Handle_FutureEffectiveDate_RecordsHistoryButDoesNotMoveYet()
    {
        var parent = SeedOrgUnit("OU-PARENT2");
        var child = SeedOrgUnit("OU-CHILD2");
        var originalParentId = child.ParentId;

        var result = await CreateHandler().Handle(
            new MoveOrgUnitCommand(child.Id, parent.Id, new DateOnly(2026, 6, 1)), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var reloaded = _fixture.DbContext.OrgUnits.Single(u => u.Id == child.Id);
        Assert.Equal(originalParentId, reloaded.ParentId); // unchanged -- still in the future

        var history = Assert.Single(_fixture.DbContext.OrgUnitParentHistories.Where(h => h.OrgUnitId == child.Id));
        Assert.Equal(parent.Id, history.ParentId);
        Assert.Equal(new DateOnly(2026, 6, 1), history.EffectiveFrom);
    }

    [Fact]
    public async Task Handle_PastEffectiveDate_MovesImmediately()
    {
        var parent = SeedOrgUnit("OU-PARENT3");
        var child = SeedOrgUnit("OU-CHILD3");

        var result = await CreateHandler().Handle(
            new MoveOrgUnitCommand(child.Id, parent.Id, new DateOnly(2026, 1, 1)), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var reloaded = _fixture.DbContext.OrgUnits.Single(u => u.Id == child.Id);
        Assert.Equal(parent.Id, reloaded.ParentId);
    }

    [Fact]
    public async Task Handle_DirectCycle_Fails()
    {
        var unit = SeedOrgUnit("OU-SELF");

        var result = await CreateHandler().Handle(new MoveOrgUnitCommand(unit.Id, unit.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("OrgUnit.CyclicParent", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_MultiHopCycle_StillDetectedForAFutureDatedMove()
    {
        var a = SeedOrgUnit("OU-A");
        var b = SeedOrgUnit("OU-B", a.Id);

        // Try to make A report to B -- A is already B's ancestor, so this is a cycle, even scheduled for the future.
        var result = await CreateHandler().Handle(new MoveOrgUnitCommand(a.Id, b.Id, new DateOnly(2026, 6, 1)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("OrgUnit.CyclicParent", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
