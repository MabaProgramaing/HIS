using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Hr.Privileges.Commands.ApprovePrivilegeRequestStage;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Application.Features.Workflow.Integration.HrPrivilege;
using GreenLand.Application.Features.Workflow.Tasks.Commands.DecideWorkflowTask;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Workflow;

/// <summary>
/// End-to-end coverage of the HR privilege-governance onboarding seams, mirroring
/// <see cref="HrRequisitionWorkflowIntegrationTests"/> but for a genuine 5-stage sequential chain that mixes
/// resolver types across four Role stages (Credentialing Officer, Medical Director, Credentials Committee
/// Chair, Medical Executive Committee Chair) and one <c>DirectManager</c> stage (the subject employee's own
/// department head, on the default "employeeId" context key).
/// </summary>
public sealed class HrPrivilegeWorkflowIntegrationTests : IDisposable
{
    private const string CredentialingOfficerRole = "Credentialing Officer";
    private const string MedicalDirectorRole = "Medical Director";
    private const string CredentialsCommitteeChairRole = "Credentials Committee Chair";
    private const string MedicalExecutiveCommitteeChairRole = "Medical Executive Committee Chair";

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Guid _facilityId;
    private readonly Guid _orgUnitId;
    private readonly Guid _submitterUserId;
    private readonly Guid _clinicalPrivilegeId;

    public HrPrivilegeWorkflowIntegrationTests()
    {
        var organization = Organization.Create("ORG", "GreenLand");
        var facility = Facility.Create(organization.Id, "MAIN", "Main Hospital", FacilityType.Hospital);
        _fixture.DbContext.Organizations.Add(organization);
        _fixture.DbContext.Facilities.Add(facility);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;

        var orgUnit = OrgUnit.Create(_facilityId, "OU-MAIN", "Surgery", OrgUnitType.Department);
        var privilege = ClinicalPrivilege.Create("APPX", "Perform appendectomy", null, "General Surgery", null);
        _fixture.DbContext.OrgUnits.Add(orgUnit);
        _fixture.DbContext.ClinicalPrivileges.Add(privilege);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        _orgUnitId = orgUnit.Id;
        _clinicalPrivilegeId = privilege.Id;

        // WorkflowDefinitionSeeder needs at least one AppUser to record as the seeded definition's
        // "publisher" -- without one it silently skips seeding any definitions at all. Also doubles as the
        // workflow instance's InitiatorId (a real foreign key to AppUsers) for every test that doesn't care
        // who submitted -- the maker/checker test uses the department head's own id instead.
        var bootstrapUser = AppUser.Create("bootstrap", "hash", PersonName.Create("Bootstrap", "User"), ContactInfo.Create("bootstrap@example.com"));
        _fixture.DbContext.AppUsers.Add(bootstrapUser);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        _submitterUserId = bootstrapUser.Id;

        WorkflowDefinitionSeeder.SeedAsync(_fixture.DbContext).GetAwaiter().GetResult();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>Creates a staff Employee+AppUser holding the given role -- for the four role-resolved stages.</summary>
    private (AppUser User, Employee Employee) CreateStaff(string number, string first, string last, string role)
    {
        // IdentitySeeder (which seeds these roles in the real app) needs IPasswordHasher/IConfiguration
        // dependencies this fixture doesn't wire up -- create-or-get the role directly instead, exactly as
        // an administrator assigning it through the real admin UI would find (or create) it.
        var roleEntity = _fixture.DbContext.Roles.SingleOrDefault(r => r.Name == role);
        if (roleEntity is null)
        {
            roleEntity = Role.Create(role, role);
            _fixture.DbContext.Roles.Add(roleEntity);
            _fixture.DbContext.SaveChanges();
        }

        var user = AppUser.Create(number.ToLowerInvariant(), "hash", PersonName.Create(first, last), ContactInfo.Create($"{number}@example.com"));
        user.AssignRole(roleEntity);
        _fixture.DbContext.AppUsers.Add(user);

        var jobFamily = JobFamily.Create($"JF-{number}", "Medical Staff");
        var job = Job.Create($"J-{number}", "Medical Staff", jobFamily.Id);
        var position = Position.Create($"POS-{number}", job.Id, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
        _fixture.DbContext.AddRange(jobFamily, job, position);

        var employee = Employee.Create(
            number, PersonName.Create(first, last), Gender.Female, new DateOnly(1980, 1, 1),
            new DateOnly(2010, 1, 1), EmployeeType.FullTime, position.Id, 1m);
        employee.LinkAppUser(user.Id);
        _fixture.DbContext.Employees.Add(employee);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (user, employee);
    }

    /// <summary>Creates a subject employee (and, unless <paramref name="employeeHasNoManager"/>, that
    /// employee's own department head, linked to an AppUser -- the department-head stage's
    /// <c>DirectManager</c>/"employeeId" resolver target).</summary>
    private (Employee Employee, AppUser? DepartmentHeadUser, Employee? DepartmentHeadEmployee) CreateSubjectEmployee(bool employeeHasNoManager = false)
    {
        Guid? departmentHeadId = null;
        AppUser? departmentHeadUser = null;
        Employee? departmentHeadEmployee = null;

        if (!employeeHasNoManager)
        {
            var dhJobFamily = JobFamily.Create("JF-DH1", "Medical Staff");
            var dhJob = Job.Create("J-DH1", "Department Head", dhJobFamily.Id);
            var dhPosition = Position.Create("POS-DH1", dhJob.Id, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
            _fixture.DbContext.AddRange(dhJobFamily, dhJob, dhPosition);

            departmentHeadUser = AppUser.Create("dh1", "hash", PersonName.Create("Salim", "Odeh"), ContactInfo.Create("dh1@example.com"));
            _fixture.DbContext.AppUsers.Add(departmentHeadUser);

            departmentHeadEmployee = Employee.Create(
                "DH1", PersonName.Create("Salim", "Odeh"), Gender.Male, new DateOnly(1975, 1, 1),
                new DateOnly(2005, 1, 1), EmployeeType.FullTime, dhPosition.Id, 1m);
            departmentHeadEmployee.LinkAppUser(departmentHeadUser.Id);
            _fixture.DbContext.Employees.Add(departmentHeadEmployee);

            _fixture.DbContext.SaveChanges();
            _fixture.DbContext.ChangeTracker.Clear();

            departmentHeadId = departmentHeadEmployee.Id;
        }

        var jobFamily = JobFamily.Create("JF-SUBJ1", "Medical Staff");
        var job = Job.Create("J-SUBJ1", "Surgeon", jobFamily.Id);
        var position = Position.Create("POS-SUBJ1", job.Id, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
        _fixture.DbContext.AddRange(jobFamily, job, position);

        var subjectUser = AppUser.Create("subj1", "hash", PersonName.Create("Nadia", "Farah"), ContactInfo.Create("subj1@example.com"));
        _fixture.DbContext.AppUsers.Add(subjectUser);

        var subjectEmployee = Employee.Create(
            "SUBJ1", PersonName.Create("Nadia", "Farah"), Gender.Female, new DateOnly(1985, 1, 1),
            new DateOnly(2015, 1, 1), EmployeeType.FullTime, position.Id, 1m, currentManagerId: departmentHeadId);
        subjectEmployee.LinkAppUser(subjectUser.Id);
        _fixture.DbContext.Employees.Add(subjectEmployee);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (subjectEmployee, departmentHeadUser, departmentHeadEmployee);
    }

    private Guid SeedPrivilegeRequestPendingApproval(Guid employeeId)
    {
        var request = PrivilegeRequest.Create(employeeId, _clinicalPrivilegeId, PrivilegeType.Initial, "Board certified, needs privileging.", null);
        request.SubmitForApproval();
        request.ClearDomainEvents();
        _fixture.DbContext.PrivilegeRequests.Add(request);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return request.Id;
    }

    private StartPrivilegeApprovalWorkflowHandler StartHandler(Guid actorId) =>
        new(_fixture.DbContext, new FakeCurrentUserService { UserId = actorId }, _clock,
            new WorkflowEngine(_fixture.DbContext, _clock),
            NullLogger<StartPrivilegeApprovalWorkflowHandler>.Instance);

    private ApplyPrivilegeWorkflowOutcomeHandler OutcomeHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, NullLogger<ApplyPrivilegeWorkflowOutcomeHandler>.Instance);

    [Fact]
    public async Task Submission_StartsCredentialingOfficerStageFirst()
    {
        var (employee, _, _) = CreateSubjectEmployee();
        var (credentialingUser, _) = CreateStaff("EMP1", "Huda", "Rashid", CredentialingOfficerRole);

        var requestId = SeedPrivilegeRequestPendingApproval(employee.Id);
        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<PrivilegeRequestSubmittedForApprovalDomainEvent>(
                new PrivilegeRequestSubmittedForApprovalDomainEvent(requestId, employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.SourceEntityId == requestId.ToString());
        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Waiting, instance.Status);

        var task = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id);
        Assert.Equal(credentialingUser.Id, task.AssigneeId);
        Assert.Contains("Review credentials", task.Title);
    }

    [Fact]
    public async Task Submission_WithEmployeeHavingNoManager_SkipsQuietly()
    {
        var (employee, _, _) = CreateSubjectEmployee(employeeHasNoManager: true);
        var requestId = SeedPrivilegeRequestPendingApproval(employee.Id);

        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<PrivilegeRequestSubmittedForApprovalDomainEvent>(
                new PrivilegeRequestSubmittedForApprovalDomainEvent(requestId, employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Empty(_fixture.DbContext.PlatformWorkflowInstances.ToList());
        Assert.Equal(PrivilegeRequestStatus.PendingApproval, _fixture.DbContext.PrivilegeRequests.Single(r => r.Id == requestId).Status);
    }

    [Fact]
    public async Task SoleCredentialingOfficer_WhoIsAlsoTheInitiator_CannotBeAssignedTheirOwnRequest()
    {
        var (employee, _, _) = CreateSubjectEmployee();
        var (credentialingUser, _) = CreateStaff("EMP1", "Huda", "Rashid", CredentialingOfficerRole);

        var requestId = SeedPrivilegeRequestPendingApproval(employee.Id);
        await StartHandler(credentialingUser.Id).Handle(
            new DomainEventNotification<PrivilegeRequestSubmittedForApprovalDomainEvent>(
                new PrivilegeRequestSubmittedForApprovalDomainEvent(requestId, employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Empty(_fixture.DbContext.PlatformWorkflowInstances.ToList());
    }

    [Fact]
    public async Task AllFiveStagesApprove_OutcomeApprovesTheRequestWithFiveAuditedApprovalsAndCreatesTheGrant()
    {
        var (employee, departmentHeadUser, departmentHeadEmployee) = CreateSubjectEmployee();
        var (credentialingUser, credentialingEmployee) = CreateStaff("EMP1", "Huda", "Rashid", CredentialingOfficerRole);
        var (directorUser, directorEmployee) = CreateStaff("EMP2", "Fadi", "Nasser", MedicalDirectorRole);
        var (committeeChairUser, committeeChairEmployee) = CreateStaff("EMP3", "Rana", "Saleh", CredentialsCommitteeChairRole);
        var (mecChairUser, mecChairEmployee) = CreateStaff("EMP4", "Omar", "Khalil", MedicalExecutiveCommitteeChairRole);

        var requestId = SeedPrivilegeRequestPendingApproval(employee.Id);
        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<PrivilegeRequestSubmittedForApprovalDomainEvent>(
                new PrivilegeRequestSubmittedForApprovalDomainEvent(requestId, employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.SourceEntityId == requestId.ToString());

        foreach (var (approverUserId, expectStatusStillWaiting) in new[]
                 {
                     (credentialingUser.Id, true),
                     (departmentHeadUser!.Id, true),
                     (directorUser.Id, true),
                     (committeeChairUser.Id, true),
                     (mecChairUser.Id, false),
                 })
        {
            var decide = new DecideWorkflowTaskCommandHandler(
                _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = approverUserId },
                new WorkflowEngine(_fixture.DbContext, _clock));

            var task = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id && t.AssigneeId == approverUserId);
            var decision = await decide.Handle(
                new DecideWorkflowTaskCommand(task.Id, GreenLand.Domain.Entities.Workflow.WorkflowDecision.Approved, "Approved."),
                CancellationToken.None);
            Assert.True(decision.IsSuccess, decision.IsFailure ? $"{decision.FirstError.Code}: {decision.FirstError.Message}" : null);
            _fixture.DbContext.ChangeTracker.Clear();

            var refreshedStatus = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instance.Id).Status;
            Assert.Equal(
                expectStatusStillWaiting ? GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Waiting
                    : GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Completed,
                refreshedStatus);
        }

        await OutcomeHandler().Handle(
            new DomainEventNotification<WorkflowInstanceCompletedDomainEvent>(
                new WorkflowInstanceCompletedDomainEvent(
                    instance.Id, HrPrivilegeWorkflowCodes.DefinitionCode, "hr", "PrivilegeRequest", requestId.ToString())),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var request = _fixture.DbContext.PrivilegeRequests.Single(r => r.Id == requestId);
        Assert.Equal(PrivilegeRequestStatus.Approved, request.Status);
        Assert.Null(request.CurrentApprovalStage);

        var grant = _fixture.DbContext.PrivilegeHistories.Single(h => h.PrivilegeRequestId == requestId);
        Assert.Equal(employee.Id, grant.EmployeeId);

        // Id (time-ordered Guid v7), not DecidedAt -- SQLite, used by this fixture, cannot ORDER BY a
        // DateTimeOffset column.
        var approvals = _fixture.DbContext.PrivilegeApprovals.Where(a => a.PrivilegeRequestId == requestId).OrderBy(a => a.Id).ToList();
        Assert.Equal(5, approvals.Count);
        Assert.Equal(credentialingEmployee.Id, approvals[0].ApproverId);
        Assert.Equal(PrivilegeApprovalStage.CredentialReview, approvals[0].Stage);
        Assert.Equal(departmentHeadEmployee!.Id, approvals[1].ApproverId);
        Assert.Equal(PrivilegeApprovalStage.DepartmentHeadReview, approvals[1].Stage);
        Assert.Equal(directorEmployee.Id, approvals[2].ApproverId);
        Assert.Equal(PrivilegeApprovalStage.MedicalDirectorReview, approvals[2].Stage);
        Assert.Equal(committeeChairEmployee.Id, approvals[3].ApproverId);
        Assert.Equal(PrivilegeApprovalStage.CredentialsCommittee, approvals[3].Stage);
        Assert.Equal(mecChairEmployee.Id, approvals[4].ApproverId);
        Assert.Equal(PrivilegeApprovalStage.MedicalExecutiveCommittee, approvals[4].Stage);
        Assert.All(approvals, a => Assert.Equal(ApprovalDecision.Approved, a.Decision));
        Assert.All(approvals, a => Assert.Null(a.CommitteeDecisionId));
    }

    [Fact]
    public async Task CredentialingOfficerRejects_OutcomeRejectsTheRequestWithoutInvolvingLaterStages()
    {
        var (employee, _, _) = CreateSubjectEmployee();
        var (credentialingUser, credentialingEmployee) = CreateStaff("EMP1", "Huda", "Rashid", CredentialingOfficerRole);
        CreateStaff("EMP2", "Fadi", "Nasser", MedicalDirectorRole);

        var requestId = SeedPrivilegeRequestPendingApproval(employee.Id);
        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<PrivilegeRequestSubmittedForApprovalDomainEvent>(
                new PrivilegeRequestSubmittedForApprovalDomainEvent(requestId, employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.SourceEntityId == requestId.ToString());
        var task = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id && t.AssigneeId == credentialingUser.Id);

        var decide = new DecideWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = credentialingUser.Id },
            new WorkflowEngine(_fixture.DbContext, _clock));
        Assert.True((await decide.Handle(
            new DecideWorkflowTaskCommand(task.Id, GreenLand.Domain.Entities.Workflow.WorkflowDecision.Rejected, "Credentials incomplete."),
            CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Rejected,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instance.Id).Status);

        await OutcomeHandler().Handle(
            new DomainEventNotification<WorkflowInstanceRejectedDomainEvent>(
                new WorkflowInstanceRejectedDomainEvent(
                    instance.Id, HrPrivilegeWorkflowCodes.DefinitionCode, "hr", "PrivilegeRequest", requestId.ToString(), "Credentials incomplete.")),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var request = _fixture.DbContext.PrivilegeRequests.Single(r => r.Id == requestId);
        Assert.Equal(PrivilegeRequestStatus.Rejected, request.Status);

        var approvals = _fixture.DbContext.PrivilegeApprovals.Where(a => a.PrivilegeRequestId == requestId).ToList();
        Assert.Single(approvals);
        Assert.Equal(credentialingEmployee.Id, approvals[0].ApproverId);
        Assert.Equal(ApprovalDecision.Rejected, approvals[0].Decision);

        Assert.Empty(_fixture.DbContext.PrivilegeHistories.Where(h => h.PrivilegeRequestId == requestId));
    }

    [Fact]
    public async Task DirectApproval_WhileWorkflowInstanceActive_IsRejected()
    {
        var (employee, _, _) = CreateSubjectEmployee();
        var requestId = SeedPrivilegeRequestPendingApproval(employee.Id);
        CreateStaff("EMP1", "Huda", "Rashid", CredentialingOfficerRole);
        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<PrivilegeRequestSubmittedForApprovalDomainEvent>(
                new PrivilegeRequestSubmittedForApprovalDomainEvent(requestId, employee.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var randomApprover = Employee.Create(
            "EMPX", PersonName.Create("Random", "Person"), Gender.Male, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime,
            _fixture.DbContext.Positions.First().Id, 1m);
        _fixture.DbContext.Employees.Add(randomApprover);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var approveHandler = new ApprovePrivilegeRequestStageCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock);
        var result = await approveHandler.Handle(
            new ApprovePrivilegeRequestStageCommand(requestId, randomApprover.Id, "Approved directly, bypassing the platform."),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PrivilegeRequest.RoutedThroughWorkflowPlatform", result.FirstError.Code);
        Assert.Equal(PrivilegeRequestStatus.PendingApproval, _fixture.DbContext.PrivilegeRequests.Single(r => r.Id == requestId).Status);
    }

    [Fact]
    public async Task DirectApproval_WithoutAnyWorkflowInstance_StillWorks()
    {
        var (employee, _, _) = CreateSubjectEmployee(employeeHasNoManager: true);
        var requestId = SeedPrivilegeRequestPendingApproval(employee.Id);

        // No roles seeded/assigned in this test, so no instance is ever started -- HR's own screens must
        // remain fully usable end to end (all five stages, driven manually).
        var jobFamily = JobFamily.Create("JF-X", "Medical Staff");
        var job = Job.Create("J-X", "Chief of Surgery", jobFamily.Id);
        var position = Position.Create("POS-X", job.Id, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
        _fixture.DbContext.AddRange(jobFamily, job, position);
        var approver = Employee.Create(
            "EMPX", PersonName.Create("Direct", "Approver"), Gender.Female, new DateOnly(1980, 1, 1),
            new DateOnly(2010, 1, 1), EmployeeType.FullTime, position.Id, 1m);
        _fixture.DbContext.Employees.Add(approver);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        foreach (var comment in new[] { "Credentialing reviewed.", "Department head approved.", "Medical Director approved.", "Committee approved.", "MEC authorized." })
        {
            var result = await new ApprovePrivilegeRequestStageCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
                .Handle(new ApprovePrivilegeRequestStageCommand(requestId, approver.Id, comment), CancellationToken.None);
            Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
            _fixture.DbContext.ChangeTracker.Clear();
        }

        Assert.Equal(PrivilegeRequestStatus.Approved, _fixture.DbContext.PrivilegeRequests.AsNoTracking().Single(r => r.Id == requestId).Status);
        Assert.NotEmpty(_fixture.DbContext.PrivilegeHistories.Where(h => h.PrivilegeRequestId == requestId));
    }

    public void Dispose() => _fixture.Dispose();
}
