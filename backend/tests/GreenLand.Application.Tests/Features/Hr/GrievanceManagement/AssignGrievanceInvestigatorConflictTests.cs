using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.GrievanceManagement.Commands.AssignGrievanceInvestigator;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Hr.GrievanceManagement;

/// <summary>
/// The handler reports the conflict as a named failure, not as a 500 (HIS-234).
///
/// <para>
/// The entity guard is where the rule cannot be bypassed; these tests cover the other half. A raw
/// <c>ArgumentException</c> reaching <c>GlobalExceptionHandler</c> is <i>"An unexpected error occurred"</i> and
/// a 500 — so the handler prechecks the same two comparisons and returns a code a client can act on. That is
/// the pattern <c>FileGrievanceCommandHandler</c> already states in its own doc comment for
/// <c>Grievance.Create</c>'s throws, rather than a second convention invented here.
/// </para>
/// </summary>
public sealed class AssignGrievanceInvestigatorConflictTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private static readonly DateOnly Filed = new(2026, 6, 1);

    [Fact]
    public async Task AssigningTheAccused_IsANamedValidationFailure()
    {
        var world = await SeedAsync();

        var result = await HandleAsync(world.GrievanceId, world.AccusedId);

        Assert.True(result.IsFailure);
        Assert.Equal("Grievance.InvestigatorIsTheAccused", result.FirstError.Code);
        Assert.Contains("not investigated by the person it is filed against", result.FirstError.Message, StringComparison.Ordinal);

        // Nothing was written: the grievance is still Filed with no investigator.
        var grievance = await _fixture.DbContext.Grievances.AsNoTracking().SingleAsync(g => g.Id == world.GrievanceId);
        Assert.Equal(GrievanceStatus.Filed, grievance.Status);
        Assert.Null(grievance.InvestigatorId);
    }

    [Fact]
    public async Task AssigningTheComplainant_IsANamedValidationFailure()
    {
        var world = await SeedAsync();

        var result = await HandleAsync(world.GrievanceId, world.ComplainantId);

        Assert.True(result.IsFailure);
        Assert.Equal("Grievance.InvestigatorIsTheComplainant", result.FirstError.Code);
    }

    [Fact]
    public async Task AssigningAnUninvolvedEmployee_StillSucceeds()
    {
        // The control, and the one that would catch a precheck written with the comparison inverted.
        var world = await SeedAsync();

        var result = await HandleAsync(world.GrievanceId, world.InvestigatorId);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var grievance = await _fixture.DbContext.Grievances.AsNoTracking().SingleAsync(g => g.Id == world.GrievanceId);
        Assert.Equal(world.InvestigatorId, grievance.InvestigatorId);
        Assert.Equal(GrievanceStatus.UnderReview, grievance.Status);
    }

    [Fact]
    public async Task AnUnknownEmployee_IsStillRefusedForItsOwnReason()
    {
        // The pre-existing check keeps its own code: a stranger is not a conflict of interest, and reporting
        // it as one would send somebody looking for the wrong problem.
        var world = await SeedAsync();

        var result = await HandleAsync(world.GrievanceId, Guid.CreateVersion7());

        Assert.True(result.IsFailure);
        Assert.Equal("Grievance.InvalidInvestigator", result.FirstError.Code);
    }

    // ---- fixture -----------------------------------------------------------------------------------

    private sealed record World(Guid GrievanceId, Guid ComplainantId, Guid AccusedId, Guid InvestigatorId);

    private async Task<World> SeedAsync()
    {
        var db = _fixture.DbContext;

        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Administration");
        var job = Job.Create("ER", "Employee Relations", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "HR", OrgUnitType.Department);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);

        db.AddRange(organization, facility, jobFamily, job, orgUnit, position);
        await db.SaveChangesAsync();

        var complainant = Employee.Create(
            "EMP-C", PersonName.Create("Cara", "Complainant"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        var accused = Employee.Create(
            "EMP-A", PersonName.Create("Alex", "Accused"), Gender.Male, new DateOnly(1985, 1, 1),
            new DateOnly(2019, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        var investigator = Employee.Create(
            "EMP-I", PersonName.Create("Ira", "Investigator"), Gender.Female, new DateOnly(1988, 1, 1),
            new DateOnly(2018, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        db.AddRange(complainant, accused, investigator);
        await db.SaveChangesAsync();

        var grievance = Grievance.Create(
            complainant.Id, isAnonymous: false, accused.Id, GrievanceCategory.Harassment,
            "Described in the complaint.", Filed, ConfidentialityLevel.Restricted);

        db.Grievances.Add(grievance);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(grievance.Id, complainant.Id, accused.Id, investigator.Id);
    }

    private Task<Result> HandleAsync(Guid grievanceId, Guid investigatorId) =>
        new AssignGrievanceInvestigatorCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new AssignGrievanceInvestigatorCommand(grievanceId, investigatorId, new DateOnly(2026, 6, 15)), CancellationToken.None);

    public void Dispose() => _fixture.Dispose();
}
