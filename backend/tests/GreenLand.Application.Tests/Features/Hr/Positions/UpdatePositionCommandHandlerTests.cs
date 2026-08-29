using GreenLand.Application.Features.Hr.Positions.Commands.UpdatePosition;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr.Positions;

/// <summary>
/// P1 gap-analysis finding: OrgUnit already refuses a move that would make it its own ancestor
/// (MoveOrgUnitCommandHandler), but Position.ReportingPositionId/FunctionalManagerPositionId had no
/// equivalent multi-hop cycle check at all -- only a single-hop self-check on the domain method itself.
/// First test coverage this handler has ever had.
/// </summary>
public sealed class UpdatePositionCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _facilityId;
    private readonly Guid _jobId;
    private readonly Guid _orgUnitId;

    public UpdatePositionCommandHandlerTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
        _jobId = job.Id;
        _orgUnitId = orgUnit.Id;
    }

    private UpdatePositionCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private Position SeedPosition(string code)
    {
        var position = Position.Create(code, _jobId, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
        _fixture.DbContext.Positions.Add(position);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return position;
    }

    private UpdatePositionCommand BuildCommand(Guid id, Guid? reportingPositionId = null, Guid? functionalManagerPositionId = null) => new(
        id, _jobId, _orgUnitId, PositionEmploymentType.FullTime, null, null, 1.0m, null,
        reportingPositionId, functionalManagerPositionId, false, false, true);

    [Fact]
    public async Task Handle_ReportingPositionFormsDirectCycle_Fails()
    {
        var a = SeedPosition("POS-A");
        var b = SeedPosition("POS-B");

        // A reports to B.
        var setup = await CreateHandler().Handle(BuildCommand(a.Id, reportingPositionId: b.Id), CancellationToken.None);
        Assert.True(setup.IsSuccess, setup.IsFailure ? setup.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        // Now try to make B report to A -- a direct two-hop cycle (A -> B -> A).
        var result = await CreateHandler().Handle(BuildCommand(b.Id, reportingPositionId: a.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Position.CyclicReportingChain", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ReportingPositionFormsMultiHopCycle_Fails()
    {
        var a = SeedPosition("POS-A2");
        var b = SeedPosition("POS-B2");
        var c = SeedPosition("POS-C2");

        // A -> B -> C.
        Assert.True((await CreateHandler().Handle(BuildCommand(a.Id, reportingPositionId: b.Id), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.True((await CreateHandler().Handle(BuildCommand(b.Id, reportingPositionId: c.Id), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // Now try C -> A, closing the loop three hops later.
        var result = await CreateHandler().Handle(BuildCommand(c.Id, reportingPositionId: a.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Position.CyclicReportingChain", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ReportingPositionValidChain_Succeeds()
    {
        var a = SeedPosition("POS-A3");
        var b = SeedPosition("POS-B3");

        var result = await CreateHandler().Handle(BuildCommand(a.Id, reportingPositionId: b.Id), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
    }

    [Fact]
    public async Task Handle_FunctionalManagerFormsCycle_Fails()
    {
        var a = SeedPosition("POS-A4");
        var b = SeedPosition("POS-B4");

        Assert.True((await CreateHandler().Handle(BuildCommand(a.Id, functionalManagerPositionId: b.Id), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(BuildCommand(b.Id, functionalManagerPositionId: a.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Position.CyclicFunctionalManagerChain", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ReportingAndFunctionalManagerChainsAreIndependent_DoesNotFalselyDetectCycle()
    {
        var a = SeedPosition("POS-A5");
        var b = SeedPosition("POS-B5");

        // A reports to B on the direct-line chain -- a separate functional-manager assignment pointing
        // the other way around should not be treated as a cycle, since the two chains are independent.
        Assert.True((await CreateHandler().Handle(BuildCommand(a.Id, reportingPositionId: b.Id), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(BuildCommand(b.Id, functionalManagerPositionId: a.Id), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
    }

    public void Dispose() => _fixture.Dispose();
}
