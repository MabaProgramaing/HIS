using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.ApprovePayrollRun;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Application.Features.Workflow.Integration.HrPayroll;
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
/// End-to-end coverage of the HR payroll onboarding seams, mirroring <see cref="HrLeaveWorkflowIntegrationTests"/>
/// but for a genuine 2-stage sequential chain (Payroll Officer role, then Payroll Finalizer role) -- the
/// real maker/checker boundary the spec's §33.2/§51 gap called out as missing (a client-supplied
/// ApproverId, unchecked against the run's creator, with Create/Approve/Post sharing one permission code).
/// </summary>
public sealed class HrPayrollWorkflowIntegrationTests : IDisposable
{
    private const string PayrollOfficerRole = "Payroll Officer";
    private const string PayrollFinalizerRole = "Payroll Finalizer";

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Guid _facilityId;
    private readonly Guid _submitterUserId;

    public HrPayrollWorkflowIntegrationTests()
    {
        var organization = Organization.Create("ORG", "GreenLand");
        var facility = Facility.Create(organization.Id, "MAIN", "Main Hospital", FacilityType.Hospital);
        _fixture.DbContext.Organizations.Add(organization);
        _fixture.DbContext.Facilities.Add(facility);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;

        // WorkflowDefinitionSeeder needs at least one AppUser to record as the seeded definition's
        // "publisher" (mirroring the real bootstrap-admin-exists-first sequence in production) -- without
        // one it silently skips seeding any definitions at all. Also doubles as the workflow instance's
        // InitiatorId (a real foreign key to AppUsers) for every test that doesn't care who submitted --
        // the maker/checker test uses a Payroll Officer's own id instead.
        var bootstrapUser = AppUser.Create("bootstrap", "hash", PersonName.Create("Bootstrap", "User"), ContactInfo.Create("bootstrap@example.com"));
        _fixture.DbContext.AppUsers.Add(bootstrapUser);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        _submitterUserId = bootstrapUser.Id;

        WorkflowDefinitionSeeder.SeedAsync(_fixture.DbContext).GetAwaiter().GetResult();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private (AppUser User, Employee Employee) CreateStaff(string number, string first, string last, string role)
    {
        // IdentitySeeder (which seeds these two roles in the real app) needs IPasswordHasher/IConfiguration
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

        var organization = _fixture.DbContext.Organizations.First();
        var jobFamily = JobFamily.Create($"JF-{number}", "Finance");
        var orgUnit = OrgUnit.Create(_facilityId, $"OU-{number}", "Payroll", OrgUnitType.Department);
        var job = Job.Create($"J-{number}", "Payroll Staff", jobFamily.Id);
        var position = Position.Create($"POS-{number}", job.Id, _facilityId, orgUnit.Id, PositionEmploymentType.FullTime);
        _fixture.DbContext.JobFamilies.Add(jobFamily);
        _fixture.DbContext.OrgUnits.Add(orgUnit);
        _fixture.DbContext.Jobs.Add(job);
        _fixture.DbContext.Positions.Add(position);

        var employee = Employee.Create(
            number, PersonName.Create(first, last), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1m);
        employee.LinkAppUser(user.Id);
        _fixture.DbContext.Employees.Add(employee);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (user, employee);
    }

    private Guid SeedRunPendingApproval(DateOnly periodStart, DateOnly periodEnd)
    {
        var run = PayrollRun.Create($"PR-{Guid.NewGuid():N}", _facilityId, PayrollRunType.Regular, periodStart, periodEnd, null);
        run.StartDataCollection();
        run.Calculate(hasExceptions: false, exceptionSummary: null);
        run.Validate();
        run.CompleteExceptionReview();
        run.SubmitForApproval();
        run.ClearDomainEvents();
        _fixture.DbContext.PayrollRuns.Add(run);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return run.Id;
    }

    private StartPayrollApprovalWorkflowHandler StartHandler(Guid actorId) =>
        new(_fixture.DbContext, new FakeCurrentUserService { UserId = actorId }, _clock,
            new WorkflowEngine(_fixture.DbContext, _clock),
            NullLogger<StartPayrollApprovalWorkflowHandler>.Instance);

    private ApplyPayrollWorkflowOutcomeHandler OutcomeHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, NullLogger<ApplyPayrollWorkflowOutcomeHandler>.Instance);

    [Fact]
    public async Task Submission_StartsPayrollOfficerStageFirst()
    {
        var (officerUser, _) = CreateStaff("EMP1", "Huda", "Rashid", PayrollOfficerRole);
        CreateStaff("EMP2", "Fadi", "Nasser", PayrollFinalizerRole);

        var runId = SeedRunPendingApproval(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31));
        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<PayrollRunSubmittedForApprovalDomainEvent>(
                new PayrollRunSubmittedForApprovalDomainEvent(runId, _facilityId)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.SourceEntityId == runId.ToString());
        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Waiting, instance.Status);

        var task = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id);
        Assert.Equal(officerUser.Id, task.AssigneeId);
        Assert.Contains("Review payroll run", task.Title);
    }

    [Fact]
    public async Task Submission_WithNoOneHoldingEitherRole_SkipsQuietly()
    {
        var runId = SeedRunPendingApproval(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31));
        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<PayrollRunSubmittedForApprovalDomainEvent>(
                new PayrollRunSubmittedForApprovalDomainEvent(runId, _facilityId)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Empty(_fixture.DbContext.PlatformWorkflowInstances.ToList());
        Assert.Equal(PayrollRunStatus.PendingApproval, _fixture.DbContext.PayrollRuns.Single(r => r.Id == runId).Status);
    }

    [Fact]
    public async Task SoleOfficer_WhoIsAlsoTheInitiator_CannotBeAssignedTheirOwnRun()
    {
        // The exact maker/checker gap the spec flagged: today, a client-supplied ApproverId is never
        // checked against who submitted the run. On the platform, if the ONLY Payroll Officer is also the
        // person who submitted this run, they are structurally excluded from the candidate pool -- the
        // workflow fails to start rather than letting them decide their own submission.
        var (officerUser, _) = CreateStaff("EMP1", "Huda", "Rashid", PayrollOfficerRole);
        CreateStaff("EMP2", "Fadi", "Nasser", PayrollFinalizerRole);

        var runId = SeedRunPendingApproval(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31));
        await StartHandler(officerUser.Id).Handle(
            new DomainEventNotification<PayrollRunSubmittedForApprovalDomainEvent>(
                new PayrollRunSubmittedForApprovalDomainEvent(runId, _facilityId)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Empty(_fixture.DbContext.PlatformWorkflowInstances.ToList());
    }

    [Fact]
    public async Task BothStagesApprove_OutcomeFinalizesTheRunWithTwoAuditedApprovals()
    {
        var (officerUser, officerEmployee) = CreateStaff("EMP1", "Huda", "Rashid", PayrollOfficerRole);
        var (finalizerUser, finalizerEmployee) = CreateStaff("EMP2", "Fadi", "Nasser", PayrollFinalizerRole);

        var runId = SeedRunPendingApproval(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31));
        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<PayrollRunSubmittedForApprovalDomainEvent>(
                new PayrollRunSubmittedForApprovalDomainEvent(runId, _facilityId)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.SourceEntityId == runId.ToString());
        var decide = new DecideWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = officerUser.Id },
            new WorkflowEngine(_fixture.DbContext, _clock));

        var officerTask = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id && t.AssigneeId == officerUser.Id);
        Assert.True((await decide.Handle(
            new DecideWorkflowTaskCommand(officerTask.Id, GreenLand.Domain.Entities.Workflow.WorkflowDecision.Approved, "Looks correct."),
            CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // Officer approval alone must not finalize the run -- Finance still owns the second stage.
        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Waiting,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instance.Id).Status);

        var financeDecide = new DecideWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = finalizerUser.Id },
            new WorkflowEngine(_fixture.DbContext, _clock));
        var financeTask = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id && t.AssigneeId == finalizerUser.Id);
        Assert.True((await financeDecide.Handle(
            new DecideWorkflowTaskCommand(financeTask.Id, GreenLand.Domain.Entities.Workflow.WorkflowDecision.Approved, "Authorized."),
            CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Completed,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instance.Id).Status);

        await OutcomeHandler().Handle(
            new DomainEventNotification<WorkflowInstanceCompletedDomainEvent>(
                new WorkflowInstanceCompletedDomainEvent(
                    instance.Id, HrPayrollWorkflowCodes.DefinitionCode, "hr", "PayrollRun", runId.ToString())),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var run = _fixture.DbContext.PayrollRuns.Single(r => r.Id == runId);
        Assert.Equal(PayrollRunStatus.Finalized, run.Status);
        Assert.NotNull(run.FinalizedAt);

        // Id (time-ordered Guid v7), not DecidedAt -- SQLite, used by this fixture, cannot ORDER BY a
        // DateTimeOffset column.
        var approvals = _fixture.DbContext.PayrollRunApprovals.Where(a => a.PayrollRunId == runId).OrderBy(a => a.Id).ToList();
        Assert.Equal(2, approvals.Count);
        Assert.Equal(officerEmployee.Id, approvals[0].ApproverId);
        Assert.Equal(PayrollApprovalStage.HrApproval, approvals[0].Stage);
        Assert.Equal(finalizerEmployee.Id, approvals[1].ApproverId);
        Assert.Equal(PayrollApprovalStage.FinanceApproval, approvals[1].Stage);
    }

    [Fact]
    public async Task OfficerRejects_OutcomeRejectsTheRunWithoutInvolvingFinance()
    {
        var (officerUser, officerEmployee) = CreateStaff("EMP1", "Huda", "Rashid", PayrollOfficerRole);
        CreateStaff("EMP2", "Fadi", "Nasser", PayrollFinalizerRole);

        var runId = SeedRunPendingApproval(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31));
        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<PayrollRunSubmittedForApprovalDomainEvent>(
                new PayrollRunSubmittedForApprovalDomainEvent(runId, _facilityId)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.SourceEntityId == runId.ToString());
        var officerTask = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id && t.AssigneeId == officerUser.Id);

        var decide = new DecideWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = officerUser.Id },
            new WorkflowEngine(_fixture.DbContext, _clock));
        Assert.True((await decide.Handle(
            new DecideWorkflowTaskCommand(officerTask.Id, GreenLand.Domain.Entities.Workflow.WorkflowDecision.Rejected, "Numbers look wrong."),
            CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Rejected,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instance.Id).Status);

        await OutcomeHandler().Handle(
            new DomainEventNotification<WorkflowInstanceRejectedDomainEvent>(
                new WorkflowInstanceRejectedDomainEvent(
                    instance.Id, HrPayrollWorkflowCodes.DefinitionCode, "hr", "PayrollRun", runId.ToString(), "Numbers look wrong.")),
            CancellationToken.None)
            ;
        _fixture.DbContext.ChangeTracker.Clear();

        var run = _fixture.DbContext.PayrollRuns.Single(r => r.Id == runId);
        Assert.Equal(PayrollRunStatus.Rejected, run.Status);

        var approvals = _fixture.DbContext.PayrollRunApprovals.Where(a => a.PayrollRunId == runId).ToList();
        Assert.Single(approvals);
        Assert.Equal(officerEmployee.Id, approvals[0].ApproverId);
    }

    [Fact]
    public async Task DirectApproval_WhileWorkflowInstanceActive_IsRejected()
    {
        CreateStaff("EMP1", "Huda", "Rashid", PayrollOfficerRole);
        CreateStaff("EMP2", "Fadi", "Nasser", PayrollFinalizerRole);

        var runId = SeedRunPendingApproval(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31));
        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<PayrollRunSubmittedForApprovalDomainEvent>(
                new PayrollRunSubmittedForApprovalDomainEvent(runId, _facilityId)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var randomApprover = Employee.Create(
            "EMPX", PersonName.Create("Random", "Person"), Gender.Male, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime,
            _fixture.DbContext.Positions.First().Id, 1m);
        _fixture.DbContext.Employees.Add(randomApprover);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var approveHandler = new ApprovePayrollRunCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock);
        var result = await approveHandler.Handle(
            new ApprovePayrollRunCommand(runId, randomApprover.Id, "Approved directly, bypassing the platform."),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PayrollRun.RoutedThroughWorkflowPlatform", result.FirstError.Code);
        Assert.Equal(PayrollRunStatus.PendingApproval, _fixture.DbContext.PayrollRuns.Single(r => r.Id == runId).Status);
    }

    [Fact]
    public async Task DirectApproval_WithoutAnyWorkflowInstance_StillWorks()
    {
        var runId = SeedRunPendingApproval(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31));

        // No roles seeded/assigned in this test, so no instance is ever started -- HR's own screens
        // must remain fully usable end to end (both stages, driven manually).
        var jobFamily = JobFamily.Create("JF-X", "Finance");
        var orgUnit = OrgUnit.Create(_facilityId, "OU-X", "Payroll", OrgUnitType.Department);
        var job = Job.Create("J-X", "Payroll Staff", jobFamily.Id);
        var position = Position.Create("POS-X", job.Id, _facilityId, orgUnit.Id, PositionEmploymentType.FullTime);
        _fixture.DbContext.AddRange(jobFamily, orgUnit, job, position);
        var employee = Employee.Create(
            "EMPX", PersonName.Create("Direct", "Approver"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1m);
        _fixture.DbContext.Employees.Add(employee);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var first = await new ApprovePayrollRunCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new ApprovePayrollRunCommand(runId, employee.Id, "HR approved."), CancellationToken.None);
        Assert.True(first.IsSuccess, first.IsFailure ? $"{first.FirstError.Code}: {first.FirstError.Message}" : null);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(PayrollRunStatus.PendingApproval, _fixture.DbContext.PayrollRuns.AsNoTracking().Single(r => r.Id == runId).Status);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await new ApprovePayrollRunCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new ApprovePayrollRunCommand(runId, employee.Id, "Finance approved."), CancellationToken.None);
        Assert.True(second.IsSuccess, second.IsFailure ? $"{second.FirstError.Code}: {second.FirstError.Message}" : null);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(PayrollRunStatus.Finalized, _fixture.DbContext.PayrollRuns.AsNoTracking().Single(r => r.Id == runId).Status);
    }

    public void Dispose() => _fixture.Dispose();
}
