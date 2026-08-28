using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Hr.Requisitions.Commands.ApproveRequisitionStage;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Application.Features.Workflow.Integration.HrRequisition;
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
/// End-to-end coverage of the HR requisition onboarding seams, mirroring <see cref="HrPayrollWorkflowIntegrationTests"/>
/// but for a genuine 4-stage sequential chain (the hiring manager's own manager via the <c>DirectManager</c>
/// resolver keyed on "hiringManagerId", then HR Officer, Finance Approver, and Executive Approver roles in
/// turn) -- replacing the earlier hardcoded <see cref="RequisitionApprovalStage"/> progression driven purely
/// by whichever employee id the client passed in.
/// </summary>
public sealed class HrRequisitionWorkflowIntegrationTests : IDisposable
{
    private const string HrOfficerRole = "HR Officer";
    private const string FinanceApproverRole = "Finance Approver";
    private const string ExecutiveApproverRole = "Executive Approver";

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Guid _facilityId;
    private readonly Guid _orgUnitId;
    private readonly Guid _submitterUserId;

    public HrRequisitionWorkflowIntegrationTests()
    {
        var organization = Organization.Create("ORG", "GreenLand");
        var facility = Facility.Create(organization.Id, "MAIN", "Main Hospital", FacilityType.Hospital);
        _fixture.DbContext.Organizations.Add(organization);
        _fixture.DbContext.Facilities.Add(facility);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;

        var orgUnit = OrgUnit.Create(_facilityId, "OU-MAIN", "Recruitment", OrgUnitType.Department);
        _fixture.DbContext.OrgUnits.Add(orgUnit);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        _orgUnitId = orgUnit.Id;

        // WorkflowDefinitionSeeder needs at least one AppUser to record as the seeded definition's
        // "publisher" -- without one it silently skips seeding any definitions at all. Also doubles as the
        // workflow instance's InitiatorId (a real foreign key to AppUsers) for every test that doesn't care
        // who submitted -- the maker/checker test uses the department manager's own id instead.
        var bootstrapUser = AppUser.Create("bootstrap", "hash", PersonName.Create("Bootstrap", "User"), ContactInfo.Create("bootstrap@example.com"));
        _fixture.DbContext.AppUsers.Add(bootstrapUser);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        _submitterUserId = bootstrapUser.Id;

        WorkflowDefinitionSeeder.SeedAsync(_fixture.DbContext).GetAwaiter().GetResult();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>Creates a staff Employee+AppUser holding the given role -- for the three role-resolved stages (HR/Finance/Executive).</summary>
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

        var jobFamily = JobFamily.Create($"JF-{number}", "Corporate");
        var job = Job.Create($"J-{number}", "Corporate Staff", jobFamily.Id);
        var position = Position.Create($"POS-{number}", job.Id, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
        _fixture.DbContext.AddRange(jobFamily, job, position);

        var employee = Employee.Create(
            number, PersonName.Create(first, last), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1m);
        employee.LinkAppUser(user.Id);
        _fixture.DbContext.Employees.Add(employee);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (user, employee);
    }

    /// <summary>Creates a hiring manager (and, unless <paramref name="managerHasNoManagerOfTheirOwn"/>, that
    /// hiring manager's own department manager, linked to an AppUser -- the department-manager stage's
    /// <c>DirectManager</c>/"hiringManagerId" resolver target, which needs no role membership at all).</summary>
    private (Employee HiringManager, AppUser? DepartmentManagerUser, Employee? DepartmentManagerEmployee) CreateHiringManager(
        bool managerHasNoManagerOfTheirOwn = false)
    {
        Guid? departmentManagerId = null;
        AppUser? departmentManagerUser = null;
        Employee? departmentManagerEmployee = null;

        if (!managerHasNoManagerOfTheirOwn)
        {
            var dmJobFamily = JobFamily.Create("JF-DM1", "Corporate");
            var dmJob = Job.Create("J-DM1", "Department Manager", dmJobFamily.Id);
            var dmPosition = Position.Create("POS-DM1", dmJob.Id, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
            _fixture.DbContext.AddRange(dmJobFamily, dmJob, dmPosition);

            departmentManagerUser = AppUser.Create("dm1", "hash", PersonName.Create("Salim", "Odeh"), ContactInfo.Create("dm1@example.com"));
            _fixture.DbContext.AppUsers.Add(departmentManagerUser);

            departmentManagerEmployee = Employee.Create(
                "DM1", PersonName.Create("Salim", "Odeh"), Gender.Male, new DateOnly(1980, 1, 1),
                new DateOnly(2010, 1, 1), EmployeeType.FullTime, dmPosition.Id, 1m);
            departmentManagerEmployee.LinkAppUser(departmentManagerUser.Id);
            _fixture.DbContext.Employees.Add(departmentManagerEmployee);

            _fixture.DbContext.SaveChanges();
            _fixture.DbContext.ChangeTracker.Clear();

            departmentManagerId = departmentManagerEmployee.Id;
        }

        var jobFamily = JobFamily.Create("JF-HM1", "Corporate");
        var job = Job.Create("J-HM1", "Hiring Manager", jobFamily.Id);
        var position = Position.Create("POS-HM1", job.Id, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
        _fixture.DbContext.AddRange(jobFamily, job, position);

        var hiringManagerUser = AppUser.Create("hm1", "hash", PersonName.Create("Nadia", "Farah"), ContactInfo.Create("hm1@example.com"));
        _fixture.DbContext.AppUsers.Add(hiringManagerUser);

        var hiringManager = Employee.Create(
            "HM1", PersonName.Create("Nadia", "Farah"), Gender.Female, new DateOnly(1985, 1, 1),
            new DateOnly(2015, 1, 1), EmployeeType.FullTime, position.Id, 1m, currentManagerId: departmentManagerId);
        hiringManager.LinkAppUser(hiringManagerUser.Id);
        _fixture.DbContext.Employees.Add(hiringManager);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (hiringManager, departmentManagerUser, departmentManagerEmployee);
    }

    private (Guid RequisitionId, Guid PositionId) SeedRequisitionPendingApproval(Guid hiringManagerId)
    {
        var jobFamily = JobFamily.Create($"JF-VAC-{Guid.NewGuid():N}"[..12], "Nursing");
        var job = Job.Create($"J-VAC-{Guid.NewGuid():N}"[..12], "Staff Nurse", jobFamily.Id);
        var vacantPosition = Position.Create($"POS-VAC-{Guid.NewGuid():N}"[..12], job.Id, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
        _fixture.DbContext.AddRange(jobFamily, job, vacantPosition);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var requisition = RecruitmentRequisition.Create(
            $"REQ-{Guid.NewGuid():N}", vacantPosition.Id, RequisitionType.NewPosition, null, 1,
            "Ward is understaffed.", 50000m, 4000m, 6000m, hiringManagerId, null,
            RequisitionPriority.Normal, null, RecruitmentChannel.JobBoard);
        requisition.SubmitForApproval();
        requisition.ClearDomainEvents();
        _fixture.DbContext.RecruitmentRequisitions.Add(requisition);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (requisition.Id, vacantPosition.Id);
    }

    private StartRequisitionApprovalWorkflowHandler StartHandler(Guid actorId) =>
        new(_fixture.DbContext, new FakeCurrentUserService { UserId = actorId }, _clock,
            new WorkflowEngine(_fixture.DbContext, _clock),
            NullLogger<StartRequisitionApprovalWorkflowHandler>.Instance);

    private ApplyRequisitionWorkflowOutcomeHandler OutcomeHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, NullLogger<ApplyRequisitionWorkflowOutcomeHandler>.Instance);

    [Fact]
    public async Task Submission_StartsDepartmentManagerStageFirst()
    {
        var (hiringManager, departmentManagerUser, _) = CreateHiringManager();
        var (requisitionId, _) = SeedRequisitionPendingApproval(hiringManager.Id);

        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<RequisitionSubmittedForApprovalDomainEvent>(
                new RequisitionSubmittedForApprovalDomainEvent(requisitionId, hiringManager.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.SourceEntityId == requisitionId.ToString());
        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Waiting, instance.Status);

        var task = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id);
        Assert.Equal(departmentManagerUser!.Id, task.AssigneeId);
        Assert.Contains("Approve requisition", task.Title);
    }

    [Fact]
    public async Task Submission_WithHiringManagerHavingNoManager_SkipsQuietly()
    {
        var (hiringManager, _, _) = CreateHiringManager(managerHasNoManagerOfTheirOwn: true);
        var (requisitionId, _) = SeedRequisitionPendingApproval(hiringManager.Id);

        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<RequisitionSubmittedForApprovalDomainEvent>(
                new RequisitionSubmittedForApprovalDomainEvent(requisitionId, hiringManager.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Empty(_fixture.DbContext.PlatformWorkflowInstances.ToList());
        Assert.Equal(RequisitionStatus.PendingApproval, _fixture.DbContext.RecruitmentRequisitions.Single(r => r.Id == requisitionId).Status);
    }

    [Fact]
    public async Task SoleDepartmentManager_WhoIsAlsoTheInitiator_CannotBeAssignedTheirOwnRequisition()
    {
        // The exact maker/checker gap the spec flagged for every other approval chain: if the ONLY
        // eligible department-manager approver is also the person who submitted this requisition, they are
        // structurally excluded from the candidate pool -- the workflow fails to start rather than letting
        // them decide their own submission.
        var (hiringManager, departmentManagerUser, _) = CreateHiringManager();
        var (requisitionId, _) = SeedRequisitionPendingApproval(hiringManager.Id);

        await StartHandler(departmentManagerUser!.Id).Handle(
            new DomainEventNotification<RequisitionSubmittedForApprovalDomainEvent>(
                new RequisitionSubmittedForApprovalDomainEvent(requisitionId, hiringManager.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Empty(_fixture.DbContext.PlatformWorkflowInstances.ToList());
    }

    [Fact]
    public async Task AllFourStagesApprove_OutcomeApprovesTheRequisitionWithFourAuditedApprovals()
    {
        var (hiringManager, departmentManagerUser, departmentManagerEmployee) = CreateHiringManager();
        var (hrUser, hrEmployee) = CreateStaff("EMP1", "Huda", "Rashid", HrOfficerRole);
        var (financeUser, financeEmployee) = CreateStaff("EMP2", "Fadi", "Nasser", FinanceApproverRole);
        var (executiveUser, executiveEmployee) = CreateStaff("EMP3", "Rana", "Saleh", ExecutiveApproverRole);

        var (requisitionId, _) = SeedRequisitionPendingApproval(hiringManager.Id);
        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<RequisitionSubmittedForApprovalDomainEvent>(
                new RequisitionSubmittedForApprovalDomainEvent(requisitionId, hiringManager.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.SourceEntityId == requisitionId.ToString());

        foreach (var (approverUserId, expectStatusStillWaiting) in new[]
                 {
                     (departmentManagerUser!.Id, true),
                     (hrUser.Id, true),
                     (financeUser.Id, true),
                     (executiveUser.Id, false),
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
                    instance.Id, HrRequisitionWorkflowCodes.DefinitionCode, "hr", "RecruitmentRequisition", requisitionId.ToString())),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var requisition = _fixture.DbContext.RecruitmentRequisitions.Single(r => r.Id == requisitionId);
        Assert.Equal(RequisitionStatus.Approved, requisition.Status);
        Assert.Null(requisition.CurrentApprovalStage);

        // Id (time-ordered Guid v7), not DecidedAt -- SQLite, used by this fixture, cannot ORDER BY a
        // DateTimeOffset column.
        var approvals = _fixture.DbContext.RequisitionApprovals.Where(a => a.RequisitionId == requisitionId).OrderBy(a => a.Id).ToList();
        Assert.Equal(4, approvals.Count);
        Assert.Equal(departmentManagerEmployee!.Id, approvals[0].ApproverId);
        Assert.Equal(RequisitionApprovalStage.DepartmentManager, approvals[0].Stage);
        Assert.Equal(hrEmployee.Id, approvals[1].ApproverId);
        Assert.Equal(RequisitionApprovalStage.Hr, approvals[1].Stage);
        Assert.Equal(financeEmployee.Id, approvals[2].ApproverId);
        Assert.Equal(RequisitionApprovalStage.Finance, approvals[2].Stage);
        Assert.Equal(executiveEmployee.Id, approvals[3].ApproverId);
        Assert.Equal(RequisitionApprovalStage.Executive, approvals[3].Stage);
        Assert.All(approvals, a => Assert.Equal(ApprovalDecision.Approved, a.Decision));
    }

    [Fact]
    public async Task DepartmentManagerRejects_OutcomeRejectsTheRequisitionWithoutInvolvingLaterStages()
    {
        var (hiringManager, departmentManagerUser, departmentManagerEmployee) = CreateHiringManager();
        CreateStaff("EMP1", "Huda", "Rashid", HrOfficerRole);

        var (requisitionId, _) = SeedRequisitionPendingApproval(hiringManager.Id);
        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<RequisitionSubmittedForApprovalDomainEvent>(
                new RequisitionSubmittedForApprovalDomainEvent(requisitionId, hiringManager.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.SourceEntityId == requisitionId.ToString());
        var task = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id && t.AssigneeId == departmentManagerUser!.Id);

        var decide = new DecideWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = departmentManagerUser.Id },
            new WorkflowEngine(_fixture.DbContext, _clock));
        Assert.True((await decide.Handle(
            new DecideWorkflowTaskCommand(task.Id, GreenLand.Domain.Entities.Workflow.WorkflowDecision.Rejected, "Not justified."),
            CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Rejected,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instance.Id).Status);

        await OutcomeHandler().Handle(
            new DomainEventNotification<WorkflowInstanceRejectedDomainEvent>(
                new WorkflowInstanceRejectedDomainEvent(
                    instance.Id, HrRequisitionWorkflowCodes.DefinitionCode, "hr", "RecruitmentRequisition", requisitionId.ToString(), "Not justified.")),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var requisition = _fixture.DbContext.RecruitmentRequisitions.Single(r => r.Id == requisitionId);
        Assert.Equal(RequisitionStatus.Rejected, requisition.Status);

        var approvals = _fixture.DbContext.RequisitionApprovals.Where(a => a.RequisitionId == requisitionId).ToList();
        Assert.Single(approvals);
        Assert.Equal(departmentManagerEmployee!.Id, approvals[0].ApproverId);
        Assert.Equal(ApprovalDecision.Rejected, approvals[0].Decision);
    }

    [Fact]
    public async Task DirectApproval_WhileWorkflowInstanceActive_IsRejected()
    {
        var (hiringManager, _, _) = CreateHiringManager();
        var (requisitionId, _) = SeedRequisitionPendingApproval(hiringManager.Id);
        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<RequisitionSubmittedForApprovalDomainEvent>(
                new RequisitionSubmittedForApprovalDomainEvent(requisitionId, hiringManager.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var randomApprover = Employee.Create(
            "EMPX", PersonName.Create("Random", "Person"), Gender.Male, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime,
            _fixture.DbContext.Positions.First().Id, 1m);
        _fixture.DbContext.Employees.Add(randomApprover);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var approveHandler = new ApproveRequisitionStageCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock);
        var result = await approveHandler.Handle(
            new ApproveRequisitionStageCommand(requisitionId, randomApprover.Id, "Approved directly, bypassing the platform."),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Requisition.RoutedThroughWorkflowPlatform", result.FirstError.Code);
        Assert.Equal(RequisitionStatus.PendingApproval, _fixture.DbContext.RecruitmentRequisitions.Single(r => r.Id == requisitionId).Status);
    }

    [Fact]
    public async Task DirectApproval_WithoutAnyWorkflowInstance_StillWorks()
    {
        // No hiring manager chain / roles seeded, so no instance is ever started -- HR's own screens must
        // remain fully usable end to end (all four stages, driven manually).
        var jobFamily = JobFamily.Create("JF-X", "Nursing");
        var job = Job.Create("J-X", "Staff Nurse", jobFamily.Id);
        var vacantPosition = Position.Create("POS-X", job.Id, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
        _fixture.DbContext.AddRange(jobFamily, job, vacantPosition);
        var approverPosition = Position.Create("POS-Y", job.Id, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
        _fixture.DbContext.Add(approverPosition);
        var approver = Employee.Create(
            "EMPX", PersonName.Create("Direct", "Approver"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, approverPosition.Id, 1m);
        _fixture.DbContext.Employees.Add(approver);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var requisition = RecruitmentRequisition.Create(
            $"REQ-{Guid.NewGuid():N}", vacantPosition.Id, RequisitionType.NewPosition, null, 1,
            "Ward is understaffed.", 50000m, 4000m, 6000m, approver.Id, null,
            RequisitionPriority.Normal, null, RecruitmentChannel.JobBoard);
        requisition.SubmitForApproval();
        requisition.ClearDomainEvents();
        _fixture.DbContext.RecruitmentRequisitions.Add(requisition);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        foreach (var comment in new[] { "Department manager approved.", "HR approved.", "Finance approved.", "Executive approved." })
        {
            var result = await new ApproveRequisitionStageCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
                .Handle(new ApproveRequisitionStageCommand(requisition.Id, approver.Id, comment), CancellationToken.None);
            Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
            _fixture.DbContext.ChangeTracker.Clear();
        }

        Assert.Equal(RequisitionStatus.Approved, _fixture.DbContext.RecruitmentRequisitions.AsNoTracking().Single(r => r.Id == requisition.Id).Status);
    }

    public void Dispose() => _fixture.Dispose();
}
