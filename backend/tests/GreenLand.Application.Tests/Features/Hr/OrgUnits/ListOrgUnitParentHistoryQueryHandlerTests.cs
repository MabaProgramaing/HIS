using GreenLand.Application.Features.Hr.OrgUnits.Queries.ListOrgUnitParentHistory;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.OrgUnits;

public sealed class ListOrgUnitParentHistoryQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private ListOrgUnitParentHistoryQueryHandler CreateHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Handle_MultipleVersions_ReturnsThemNewestFirstWithParentNames()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var parentA = OrgUnit.Create(facility.Id, "OU-A", "Division A", OrgUnitType.Division);
        var parentB = OrgUnit.Create(facility.Id, "OU-B", "Division B", OrgUnitType.Division);
        var child = OrgUnit.Create(facility.Id, "OU-C", "ICU", OrgUnitType.Department, parentA.Id);

        _fixture.DbContext.AddRange(organization, facility, parentA, parentB, child);
        _fixture.DbContext.AddRange(
            OrgUnitParentHistory.Create(child.Id, parentA.Id, new DateOnly(2026, 1, 1)),
            OrgUnitParentHistory.Create(child.Id, parentB.Id, new DateOnly(2026, 6, 1)));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new ListOrgUnitParentHistoryQuery(child.Id), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal("Division B", result.Value[0].ParentName); // newest first
        Assert.Equal("Division A", result.Value[1].ParentName);
    }

    public void Dispose() => _fixture.Dispose();
}
