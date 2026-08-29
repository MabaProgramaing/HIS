using GreenLand.Application.Features.Hr.OrgUnits.Commands.CreateOrgUnit;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.OrgUnits;

/// <summary>
/// P1 gap-analysis finding: org-structure effective dating -- every new OrgUnit must open its first
/// OrgUnitParentHistory row so its parent is always resolvable from creation onward. First test coverage
/// this handler has ever had.
/// </summary>
public sealed class CreateOrgUnitCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _facilityId;

    public CreateOrgUnitCommandHandlerTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        _fixture.DbContext.AddRange(organization, facility);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
    }

    private CreateOrgUnitCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, new MutableDateTimeProvider(new DateTimeOffset(2026, 3, 15, 0, 0, 0, TimeSpan.Zero)));

    [Fact]
    public async Task Handle_ValidRequest_OpensFirstParentHistoryRow()
    {
        var command = new CreateOrgUnitCommand(_facilityId, "OU1", "ICU", OrgUnitType.Department, null, null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var history = Assert.Single(_fixture.DbContext.OrgUnitParentHistories.Where(h => h.OrgUnitId == result.Value));
        Assert.Null(history.ParentId);
        Assert.Equal(new DateOnly(2026, 3, 15), history.EffectiveFrom);
    }

    [Fact]
    public async Task Handle_WithParent_RecordsParentInFirstHistoryRow()
    {
        var parent = OrgUnit.Create(_facilityId, "OU-PARENT", "Parent", OrgUnitType.Division);
        _fixture.DbContext.OrgUnits.Add(parent);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateOrgUnitCommand(_facilityId, "OU2", "ICU", OrgUnitType.Department, parent.Id, null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var history = Assert.Single(_fixture.DbContext.OrgUnitParentHistories.Where(h => h.OrgUnitId == result.Value));
        Assert.Equal(parent.Id, history.ParentId);
    }

    public void Dispose() => _fixture.Dispose();
}
