using GreenLand.Application.Features.Hr.PayrollRuns.Commands.ApprovePayrollRun;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.CreatePayrollRun;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.PostPayrollRun;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.RejectPayrollRun;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Hr.PayrollRuns;

/// <summary>
/// Covers the P0 payroll maker/checker gap from the HR spec gap-analysis
/// (docs/backend/HR/2026-08-28-hr-spec-gap-analysis-and-execution-plan.md): before this,
/// <c>ApproverId</c> was client-supplied and never checked against who created the run, and
/// <c>PostPayrollRunCommand</c> had no actor concept at all -- one user holding
/// <c>hr:payroll-runs:write</c> alone could create, approve, and post the same run. This is a
/// defense-in-depth layer independent of <see cref="Workflow.HrPayrollWorkflowIntegrationTests"/>'
/// Role-resolver-based maker/checker proof: it holds even when no Payroll Officer/Finalizer role has been
/// assigned yet (the fallback path), and it covers <c>Post</c>, which sits entirely outside the workflow
/// platform's 2-stage approval scope.
/// </summary>
public sealed class PayrollRunMakerCheckerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Guid _facilityId;
    private readonly Guid _positionId;

    public PayrollRunMakerCheckerTests()
    {
        var organization = Organization.Create("ORG", "GreenLand");
        var facility = Facility.Create(organization.Id, "MAIN", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Finance");
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "Payroll", OrgUnitType.Department);
        var job = Job.Create("J1", "Payroll Staff", jobFamily.Id);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, orgUnit, job, position);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
        _positionId = position.Id;
    }

    private (Guid EmployeeId, Guid AppUserId) CreateStaff(string number, string first, string last)
    {
        var user = AppUser.Create(number.ToLowerInvariant(), "hash", PersonName.Create(first, last), ContactInfo.Create($"{number}@example.com"));
        _fixture.DbContext.AppUsers.Add(user);

        var employee = Employee.Create(
            number, PersonName.Create(first, last), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, _positionId, 1m);
        employee.LinkAppUser(user.Id);
        _fixture.DbContext.Employees.Add(employee);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (employee.Id, user.Id);
    }

    private Guid SeedRunPendingApproval(Guid? createdByUserId, DateOnly periodStart, DateOnly periodEnd)
    {
        var run = PayrollRun.Create(
            $"PR-{Guid.NewGuid():N}", _facilityId, PayrollRunType.Regular, periodStart, periodEnd, null, createdByUserId);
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

    [Fact]
    public async Task Create_RecordsTheCreatingUserAsCreatedByUserId()
    {
        var (_, creatorUserId) = CreateStaff("EMP1", "Huda", "Rashid");

        var handler = new CreatePayrollRunCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = creatorUserId });
        var result = await handler.Handle(
            new CreatePayrollRunCommand("PR-CREATE-1", _facilityId, PayrollRunType.Regular, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), null),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Equal(creatorUserId, _fixture.DbContext.PayrollRuns.Single(r => r.Id == result.Value).CreatedByUserId);
    }

    [Fact]
    public async Task Approve_ByTheRunsOwnCreator_IsForbidden()
    {
        var (creatorEmployeeId, creatorUserId) = CreateStaff("EMP1", "Huda", "Rashid");
        var runId = SeedRunPendingApproval(creatorUserId, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        var handler = new ApprovePayrollRunCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock);
        var result = await handler.Handle(
            new ApprovePayrollRunCommand(runId, creatorEmployeeId, "Approving my own run."), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PayrollRun.CannotDecideOwnRun", result.FirstError.Code);
        Assert.Equal(PayrollRunStatus.PendingApproval, _fixture.DbContext.PayrollRuns.Single(r => r.Id == runId).Status);
    }

    [Fact]
    public async Task Approve_ByADifferentEmployee_Succeeds()
    {
        var (_, creatorUserId) = CreateStaff("EMP1", "Huda", "Rashid");
        var (approverEmployeeId, _) = CreateStaff("EMP2", "Fadi", "Nasser");
        var runId = SeedRunPendingApproval(creatorUserId, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        var handler = new ApprovePayrollRunCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock);
        var result = await handler.Handle(
            new ApprovePayrollRunCommand(runId, approverEmployeeId, "Looks correct."), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
    }

    [Fact]
    public async Task Reject_ByTheRunsOwnCreator_IsForbidden()
    {
        var (creatorEmployeeId, creatorUserId) = CreateStaff("EMP1", "Huda", "Rashid");
        var runId = SeedRunPendingApproval(creatorUserId, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        var handler = new RejectPayrollRunCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock);
        var result = await handler.Handle(
            new RejectPayrollRunCommand(runId, creatorEmployeeId, "Rejecting my own run."), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PayrollRun.CannotDecideOwnRun", result.FirstError.Code);
    }

    [Fact]
    public async Task Approve_WhenCreatedByUserIdIsUnknown_StillWorks()
    {
        // Runs created before this fix (or seeded/imported without a known creator) have a null
        // CreatedByUserId -- the check must not block them just because there's nothing to compare against.
        var (approverEmployeeId, _) = CreateStaff("EMP1", "Huda", "Rashid");
        var runId = SeedRunPendingApproval(null, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        var handler = new ApprovePayrollRunCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock);
        var result = await handler.Handle(
            new ApprovePayrollRunCommand(runId, approverEmployeeId, "Looks correct."), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
    }

    [Fact]
    public async Task Post_ByTheRunsOwnCreator_IsForbidden()
    {
        var (_, creatorUserId) = CreateStaff("EMP1", "Huda", "Rashid");
        var (financeEmployeeId, financeUserId) = CreateStaff("EMP2", "Fadi", "Nasser");
        var runId = SeedRunPendingApproval(creatorUserId, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        // Advance the run to BankPaymentGenerated using a non-creator approver so only the Post-stage
        // self-check is under test here.
        var run = _fixture.DbContext.PayrollRuns.Single(r => r.Id == runId);
        run.AdvanceApproval(_clock.UtcNow);
        run.AdvanceApproval(_clock.UtcNow);
        run.Lock(_clock.UtcNow);
        run.GenerateBankPayment();
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new PostPayrollRunCommandHandler(_fixture.UnitOfWork, new FakeCurrentUserService { UserId = creatorUserId });
        var result = await handler.Handle(new PostPayrollRunCommand(runId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PayrollRun.CannotDecideOwnRun", result.FirstError.Code);
        Assert.Equal(PayrollRunStatus.BankPaymentGenerated, _fixture.DbContext.PayrollRuns.AsNoTracking().Single(r => r.Id == runId).Status);
        _fixture.DbContext.ChangeTracker.Clear();

        var postHandler = new PostPayrollRunCommandHandler(_fixture.UnitOfWork, new FakeCurrentUserService { UserId = financeUserId });
        var postResult = await postHandler.Handle(new PostPayrollRunCommand(runId), CancellationToken.None);
        Assert.True(postResult.IsSuccess, postResult.IsFailure ? $"{postResult.FirstError.Code}: {postResult.FirstError.Message}" : null);
        Assert.Equal(PayrollRunStatus.Posted, _fixture.DbContext.PayrollRuns.AsNoTracking().Single(r => r.Id == runId).Status);
    }

    public void Dispose() => _fixture.Dispose();
}
