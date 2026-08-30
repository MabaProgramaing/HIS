using GreenLand.Application.Features.Hr.OccupationalHealth.DTOs;
using GreenLand.Application.Features.Hr.OccupationalHealth.Queries.GetOccupationalHealthAssessmentById;
using GreenLand.Application.Features.Hr.OccupationalHealth.Queries.ListOccupationalHealthAssessments;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.OccupationalHealth;

/// <summary>
/// Covers the P0 gap-analysis finding (docs/backend/HR/2026-08-28-hr-spec-gap-analysis-and-execution-plan.md)
/// that occupational health had no minimized-vs-detailed access split and no audit-on-read -- one flat
/// permission saw everything or nothing. Mirrors the exact pattern already proven for
/// <c>DisciplinaryCaseDto.WithCaseNotesMasked</c>: spec §82 explicitly allows "Fit for Work =
/// Yes/No/Restricted" at the base tier, restricting only the free-text "why" (Notes, RestrictionDetails,
/// CancellationReason) behind <c>hr:occupational-health:details:read</c>.
/// </summary>
public sealed class OccupationalHealthDetailsMaskingTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeAuditService _auditService = new();
    private readonly Guid _employeeId;

    public OccupationalHealthDetailsMaskingTests()
    {
        var organization = Organization.Create("ORG", "GreenLand");
        var facility = Facility.Create(organization.Id, "MAIN", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var job = Job.Create("J1", "Staff Nurse", jobFamily.Id);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        var employee = Employee.Create(
            "EMP1", PersonName.Create("Huda", "Rashid"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, orgUnit, job, position, employee);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _employeeId = employee.Id;
    }

    private Guid SeedCompletedAssessment()
    {
        var assessment = OccupationalHealthAssessment.Create(
            _employeeId, OccupationalAssessmentType.PeriodicExamination, new DateOnly(2026, 6, 1), "Routine annual check.");
        assessment.Complete(
            FitnessForWorkStatus.Restricted, "Dr. Amal", "No heavy lifting over 10kg.",
            new DateOnly(2026, 6, 1), new DateOnly(2026, 9, 1), new DateOnly(2027, 6, 1), DateTimeOffset.UtcNow);

        _fixture.DbContext.OccupationalHealthAssessments.Add(assessment);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return assessment.Id;
    }

    [Fact]
    public async Task GetById_WithoutDetailsPermission_MasksFreeTextButKeepsFitnessStatusAndDates()
    {
        var assessmentId = SeedCompletedAssessment();
        var currentUser = new FakeCurrentUserService { GrantedPermissions = ["hr:occupational-health:read"] };
        var handler = new GetOccupationalHealthAssessmentByIdQueryHandler(_fixture.DbContext, currentUser, _auditService);

        var result = await handler.Handle(new GetOccupationalHealthAssessmentByIdQuery(assessmentId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var dto = result.Value;
        Assert.Equal("Restricted", dto.FitnessStatus);
        Assert.Equal(new DateOnly(2026, 6, 1), dto.RestrictionStartDate);
        Assert.Equal(new DateOnly(2026, 9, 1), dto.RestrictionEndDate);
        Assert.Contains("Redacted", dto.Notes);
        Assert.Contains("Redacted", dto.RestrictionDetails);
        Assert.DoesNotContain("heavy lifting", dto.RestrictionDetails);
        Assert.Empty(_auditService.Events);
    }

    [Fact]
    public async Task GetById_WithDetailsPermission_ReturnsFullDataAndRecordsAuditEvent()
    {
        var assessmentId = SeedCompletedAssessment();
        var currentUser = new FakeCurrentUserService
        {
            UserId = Guid.NewGuid(),
            GrantedPermissions = ["hr:occupational-health:read", OccupationalHealthAssessmentDto.DetailsPermissionCode],
        };
        var handler = new GetOccupationalHealthAssessmentByIdQueryHandler(_fixture.DbContext, currentUser, _auditService);

        var result = await handler.Handle(new GetOccupationalHealthAssessmentByIdQuery(assessmentId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("No heavy lifting over 10kg.", result.Value.RestrictionDetails);
        Assert.Equal("Routine annual check.", result.Value.Notes);

        var auditEvent = Assert.Single(_auditService.Events);
        Assert.Equal("hr.occupational-health.details.viewed", auditEvent.EventType);
        Assert.Equal(currentUser.UserId, auditEvent.ActorUserId);
    }

    [Fact]
    public async Task List_WithoutDetailsPermission_MasksEveryItemAndRecordsNoAuditEvent()
    {
        SeedCompletedAssessment();
        var currentUser = new FakeCurrentUserService { GrantedPermissions = ["hr:occupational-health:read"] };
        var handler = new ListOccupationalHealthAssessmentsQueryHandler(_fixture.DbContext, currentUser, _auditService);

        var result = await handler.Handle(new ListOccupationalHealthAssessmentsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var item = Assert.Single(result.Value.Items);
        Assert.Equal("Restricted", item.FitnessStatus);
        Assert.Contains("Redacted", item.RestrictionDetails!);
        Assert.Empty(_auditService.Events);
    }

    [Fact]
    public async Task List_WithDetailsPermission_ReturnsFullDataAndRecordsOneAuditEventForTheWholePage()
    {
        SeedCompletedAssessment();
        var currentUser = new FakeCurrentUserService
        {
            UserId = Guid.NewGuid(),
            GrantedPermissions = ["hr:occupational-health:read", OccupationalHealthAssessmentDto.DetailsPermissionCode],
        };
        var handler = new ListOccupationalHealthAssessmentsQueryHandler(_fixture.DbContext, currentUser, _auditService);

        var result = await handler.Handle(new ListOccupationalHealthAssessmentsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var item = Assert.Single(result.Value.Items);
        Assert.Equal("No heavy lifting over 10kg.", item.RestrictionDetails);

        Assert.Single(_auditService.Events);
    }

    public void Dispose() => _fixture.Dispose();
}
