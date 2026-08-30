using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Hr.ExpenseClaims.Commands.ApproveExpenseClaim;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Application.Features.Workflow.Integration.HrExpenseClaim;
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
/// End-to-end coverage of the HR expense-claim onboarding seams, mirroring <see cref="HrPayrollWorkflowIntegrationTests"/>
/// for a genuine 2-stage sequential chain, but with the first stage resolved via <c>DirectManager</c> (the
/// claimant's own manager) rather than a role, and the second stage reusing the same "Finance Approver" role
/// Requisition's finance stage uses.
/// </summary>
public sealed class HrExpenseClaimWorkflowIntegrationTests : IDisposable
{
    private const string FinanceApproverRole = "Finance Approver";

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Guid _facilityId;
    private readonly Guid _orgUnitId;
    private readonly Guid _submitterUserId;

    public HrExpenseClaimWorkflowIntegrationTests()
    {
        var organization = Organization.Create("ORG", "GreenLand");
        var facility = Facility.Create(organization.Id, "MAIN", "Main Hospital", FacilityType.Hospital);
        _fixture.DbContext.Organizations.Add(organization);
        _fixture.DbContext.Facilities.Add(facility);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;

        var orgUnit = OrgUnit.Create(_facilityId, "OU-MAIN", "Finance", OrgUnitType.Department);
        _fixture.DbContext.OrgUnits.Add(orgUnit);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        _orgUnitId = orgUnit.Id;

        // WorkflowDefinitionSeeder needs at least one AppUser to record as the seeded definition's
        // "publisher" -- without one it silently skips seeding any definitions at all. Also doubles as the
        // workflow instance's InitiatorId (a real foreign key to AppUsers) for every test that doesn't care
        // who submitted -- the maker/checker test uses the manager's own id instead.
        var bootstrapUser = AppUser.Create("bootstrap", "hash", PersonName.Create("Bootstrap", "User"), ContactInfo.Create("bootstrap@example.com"));
        _fixture.DbContext.AppUsers.Add(bootstrapUser);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        _submitterUserId = bootstrapUser.Id;

        WorkflowDefinitionSeeder.SeedAsync(_fixture.DbContext).GetAwaiter().GetResult();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>Creates a staff Employee+AppUser holding the given role -- for the Finance Approver stage.</summary>
    private (AppUser User, Employee Employee) CreateStaff(string number, string first, string last, string role)
    {
        // IdentitySeeder (which seeds this role in the real app) needs IPasswordHasher/IConfiguration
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

        var jobFamily = JobFamily.Create($"JF-{number}", "Finance");
        var job = Job.Create($"J-{number}", "Finance Staff", jobFamily.Id);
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

    /// <summary>Creates a claimant (and, unless <paramref name="claimantHasNoManager"/>, that claimant's own
    /// direct manager, linked to an AppUser -- the manager-review stage's <c>DirectManager</c>/"employeeId"
    /// resolver target).</summary>
    private (Employee Claimant, AppUser? ManagerUser, Employee? ManagerEmployee) CreateClaimant(bool claimantHasNoManager = false)
    {
        Guid? managerId = null;
        AppUser? managerUser = null;
        Employee? managerEmployee = null;

        if (!claimantHasNoManager)
        {
            var mgrJobFamily = JobFamily.Create("JF-MGR1", "Operations");
            var mgrJob = Job.Create("J-MGR1", "Manager", mgrJobFamily.Id);
            var mgrPosition = Position.Create("POS-MGR1", mgrJob.Id, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
            _fixture.DbContext.AddRange(mgrJobFamily, mgrJob, mgrPosition);

            managerUser = AppUser.Create("mgr1", "hash", PersonName.Create("Salim", "Odeh"), ContactInfo.Create("mgr1@example.com"));
            _fixture.DbContext.AppUsers.Add(managerUser);

            managerEmployee = Employee.Create(
                "MGR1", PersonName.Create("Salim", "Odeh"), Gender.Male, new DateOnly(1980, 1, 1),
                new DateOnly(2010, 1, 1), EmployeeType.FullTime, mgrPosition.Id, 1m);
            managerEmployee.LinkAppUser(managerUser.Id);
            _fixture.DbContext.Employees.Add(managerEmployee);

            _fixture.DbContext.SaveChanges();
            _fixture.DbContext.ChangeTracker.Clear();

            managerId = managerEmployee.Id;
        }

        var jobFamily = JobFamily.Create("JF-CLM1", "Operations");
        var job = Job.Create("J-CLM1", "Staff", jobFamily.Id);
        var position = Position.Create("POS-CLM1", job.Id, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
        _fixture.DbContext.AddRange(jobFamily, job, position);

        var claimantUser = AppUser.Create("clm1", "hash", PersonName.Create("Nadia", "Farah"), ContactInfo.Create("clm1@example.com"));
        _fixture.DbContext.AppUsers.Add(claimantUser);

        var claimant = Employee.Create(
            "CLM1", PersonName.Create("Nadia", "Farah"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2018, 1, 1), EmployeeType.FullTime, position.Id, 1m, currentManagerId: managerId);
        claimant.LinkAppUser(claimantUser.Id);
        _fixture.DbContext.Employees.Add(claimant);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (claimant, managerUser, managerEmployee);
    }

    private Guid SeedClaimPendingApproval(Guid employeeId)
    {
        var claim = ExpenseClaim.Create(employeeId, $"EXP-{Guid.NewGuid():N}", "USD", null);
        claim.RecalculateTotal(250m);
        claim.SubmitForApproval();
        claim.ClearDomainEvents();
        _fixture.DbContext.ExpenseClaims.Add(claim);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return claim.Id;
    }

    private StartExpenseClaimApprovalWorkflowHandler StartHandler(Guid actorId) =>
        new(_fixture.DbContext, new FakeCurrentUserService { UserId = actorId }, _clock,
            new WorkflowEngine(_fixture.DbContext, _clock),
            NullLogger<StartExpenseClaimApprovalWorkflowHandler>.Instance);

    private ApplyExpenseClaimWorkflowOutcomeHandler OutcomeHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, NullLogger<ApplyExpenseClaimWorkflowOutcomeHandler>.Instance);

    [Fact]
    public async Task Submission_StartsManagerReviewStageFirst()
    {
        var (claimant, managerUser, _) = CreateClaimant();
        CreateStaff("EMP1", "Huda", "Rashid", FinanceApproverRole);

        var claimId = SeedClaimPendingApproval(claimant.Id);
        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<ExpenseClaimSubmittedForApprovalDomainEvent>(
                new ExpenseClaimSubmittedForApprovalDomainEvent(claimId, claimant.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.SourceEntityId == claimId.ToString());
        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Waiting, instance.Status);

        var task = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id);
        Assert.Equal(managerUser!.Id, task.AssigneeId);
        Assert.Contains("Approve expense claim", task.Title);
    }

    [Fact]
    public async Task Submission_WithClaimantHavingNoManager_SkipsQuietly()
    {
        var (claimant, _, _) = CreateClaimant(claimantHasNoManager: true);
        var claimId = SeedClaimPendingApproval(claimant.Id);

        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<ExpenseClaimSubmittedForApprovalDomainEvent>(
                new ExpenseClaimSubmittedForApprovalDomainEvent(claimId, claimant.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Empty(_fixture.DbContext.PlatformWorkflowInstances.ToList());
        Assert.Equal(ExpenseClaimStatus.Pending, _fixture.DbContext.ExpenseClaims.Single(c => c.Id == claimId).Status);
    }

    [Fact]
    public async Task SoleManager_WhoIsAlsoTheInitiator_CannotBeAssignedTheirOwnClaimantsClaim()
    {
        var (claimant, managerUser, _) = CreateClaimant();
        var claimId = SeedClaimPendingApproval(claimant.Id);

        await StartHandler(managerUser!.Id).Handle(
            new DomainEventNotification<ExpenseClaimSubmittedForApprovalDomainEvent>(
                new ExpenseClaimSubmittedForApprovalDomainEvent(claimId, claimant.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Empty(_fixture.DbContext.PlatformWorkflowInstances.ToList());
    }

    [Fact]
    public async Task BothStagesApprove_OutcomeApprovesTheClaimWithTwoAuditedApprovals()
    {
        var (claimant, managerUser, managerEmployee) = CreateClaimant();
        var (financeUser, financeEmployee) = CreateStaff("EMP1", "Huda", "Rashid", FinanceApproverRole);

        var claimId = SeedClaimPendingApproval(claimant.Id);
        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<ExpenseClaimSubmittedForApprovalDomainEvent>(
                new ExpenseClaimSubmittedForApprovalDomainEvent(claimId, claimant.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.SourceEntityId == claimId.ToString());
        var decide = new DecideWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = managerUser!.Id },
            new WorkflowEngine(_fixture.DbContext, _clock));

        var managerTask = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id && t.AssigneeId == managerUser.Id);
        Assert.True((await decide.Handle(
            new DecideWorkflowTaskCommand(managerTask.Id, GreenLand.Domain.Entities.Workflow.WorkflowDecision.Approved, "Looks correct."),
            CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // Manager approval alone must not finalize the claim -- Finance still owns the second stage.
        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Waiting,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instance.Id).Status);

        var financeDecide = new DecideWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = financeUser.Id },
            new WorkflowEngine(_fixture.DbContext, _clock));
        var financeTask = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id && t.AssigneeId == financeUser.Id);
        Assert.True((await financeDecide.Handle(
            new DecideWorkflowTaskCommand(financeTask.Id, GreenLand.Domain.Entities.Workflow.WorkflowDecision.Approved, "Authorized."),
            CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Completed,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instance.Id).Status);

        await OutcomeHandler().Handle(
            new DomainEventNotification<WorkflowInstanceCompletedDomainEvent>(
                new WorkflowInstanceCompletedDomainEvent(
                    instance.Id, HrExpenseClaimWorkflowCodes.DefinitionCode, "hr", "ExpenseClaim", claimId.ToString())),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var claim = _fixture.DbContext.ExpenseClaims.Single(c => c.Id == claimId);
        Assert.Equal(ExpenseClaimStatus.Approved, claim.Status);
        Assert.Null(claim.CurrentStage);

        // Id (time-ordered Guid v7), not DecidedAt -- SQLite, used by this fixture, cannot ORDER BY a
        // DateTimeOffset column.
        var approvals = _fixture.DbContext.ExpenseClaimApprovals.Where(a => a.ExpenseClaimId == claimId).OrderBy(a => a.Id).ToList();
        Assert.Equal(2, approvals.Count);
        Assert.Equal(managerEmployee!.Id, approvals[0].ApproverId);
        Assert.Equal(ExpenseApprovalStage.ManagerReview, approvals[0].Stage);
        Assert.Equal(financeEmployee.Id, approvals[1].ApproverId);
        Assert.Equal(ExpenseApprovalStage.FinanceReview, approvals[1].Stage);
    }

    [Fact]
    public async Task ManagerRejects_OutcomeRejectsTheClaimWithoutInvolvingFinance()
    {
        var (claimant, managerUser, managerEmployee) = CreateClaimant();
        CreateStaff("EMP1", "Huda", "Rashid", FinanceApproverRole);

        var claimId = SeedClaimPendingApproval(claimant.Id);
        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<ExpenseClaimSubmittedForApprovalDomainEvent>(
                new ExpenseClaimSubmittedForApprovalDomainEvent(claimId, claimant.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var instance = _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.SourceEntityId == claimId.ToString());
        var managerTask = _fixture.DbContext.WorkflowTasks.Single(t => t.WorkflowInstanceId == instance.Id && t.AssigneeId == managerUser!.Id);

        var decide = new DecideWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = managerUser.Id },
            new WorkflowEngine(_fixture.DbContext, _clock));
        Assert.True((await decide.Handle(
            new DecideWorkflowTaskCommand(managerTask.Id, GreenLand.Domain.Entities.Workflow.WorkflowDecision.Rejected, "Not a reimbursable expense."),
            CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Rejected,
            _fixture.DbContext.PlatformWorkflowInstances.Single(i => i.Id == instance.Id).Status);

        await OutcomeHandler().Handle(
            new DomainEventNotification<WorkflowInstanceRejectedDomainEvent>(
                new WorkflowInstanceRejectedDomainEvent(
                    instance.Id, HrExpenseClaimWorkflowCodes.DefinitionCode, "hr", "ExpenseClaim", claimId.ToString(), "Not a reimbursable expense.")),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var claim = _fixture.DbContext.ExpenseClaims.Single(c => c.Id == claimId);
        Assert.Equal(ExpenseClaimStatus.Rejected, claim.Status);

        var approvals = _fixture.DbContext.ExpenseClaimApprovals.Where(a => a.ExpenseClaimId == claimId).ToList();
        Assert.Single(approvals);
        Assert.Equal(managerEmployee!.Id, approvals[0].ApproverId);
    }

    [Fact]
    public async Task DirectApproval_WhileWorkflowInstanceActive_IsRejected()
    {
        var (claimant, _, _) = CreateClaimant();
        CreateStaff("EMP1", "Huda", "Rashid", FinanceApproverRole);

        var claimId = SeedClaimPendingApproval(claimant.Id);
        await StartHandler(_submitterUserId).Handle(
            new DomainEventNotification<ExpenseClaimSubmittedForApprovalDomainEvent>(
                new ExpenseClaimSubmittedForApprovalDomainEvent(claimId, claimant.Id)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var randomApprover = Employee.Create(
            "EMPX", PersonName.Create("Random", "Person"), Gender.Male, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime,
            _fixture.DbContext.Positions.First().Id, 1m);
        _fixture.DbContext.Employees.Add(randomApprover);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var approveHandler = new ApproveExpenseClaimCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock);
        var result = await approveHandler.Handle(
            new ApproveExpenseClaimCommand(claimId, randomApprover.Id, "Approved directly, bypassing the platform."),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ExpenseClaim.RoutedThroughWorkflowPlatform", result.FirstError.Code);
        Assert.Equal(ExpenseClaimStatus.Pending, _fixture.DbContext.ExpenseClaims.Single(c => c.Id == claimId).Status);
    }

    [Fact]
    public async Task DirectApproval_WithoutAnyWorkflowInstance_StillWorks()
    {
        var (claimant, _, _) = CreateClaimant(claimantHasNoManager: true);
        var claimId = SeedClaimPendingApproval(claimant.Id);

        // No Finance Approver seeded/assigned in this test either, so no instance is ever started -- HR's
        // own screens must remain fully usable end to end (both stages, driven manually).
        var jobFamily = JobFamily.Create("JF-X", "Finance");
        var job = Job.Create("J-X", "Finance Staff", jobFamily.Id);
        var position = Position.Create("POS-X", job.Id, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
        _fixture.DbContext.AddRange(jobFamily, job, position);
        var approver = Employee.Create(
            "EMPX", PersonName.Create("Direct", "Approver"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1m);
        _fixture.DbContext.Employees.Add(approver);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var first = await new ApproveExpenseClaimCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new ApproveExpenseClaimCommand(claimId, approver.Id, "Manager approved."), CancellationToken.None);
        Assert.True(first.IsSuccess, first.IsFailure ? $"{first.FirstError.Code}: {first.FirstError.Message}" : null);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(ExpenseClaimStatus.Pending, _fixture.DbContext.ExpenseClaims.AsNoTracking().Single(c => c.Id == claimId).Status);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await new ApproveExpenseClaimCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new ApproveExpenseClaimCommand(claimId, approver.Id, "Finance approved."), CancellationToken.None);
        Assert.True(second.IsSuccess, second.IsFailure ? $"{second.FirstError.Code}: {second.FirstError.Message}" : null);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(ExpenseClaimStatus.Approved, _fixture.DbContext.ExpenseClaims.AsNoTracking().Single(c => c.Id == claimId).Status);
    }

    public void Dispose() => _fixture.Dispose();
}
