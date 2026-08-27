using GreenLand.Application.Features.Hr.CompensationManagement.Commands.ApproveCompensationChangeRequest;
using GreenLand.Application.Features.Hr.CompensationManagement.Commands.SubmitCompensationChangeRequest;
using GreenLand.Application.Features.Hr.CompensationManagement.Queries.ListCompensationChangeRequestApprovals;
using GreenLand.Application.Features.Hr.Workflows.Runtime;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.CompensationManagement;

/// <summary>
/// Exercises the Phase 15 retrofit end to end against a real (SQLite in-memory) ApplicationDbContext --
/// the same scenario the task's live-API smoke test describes (publish a 2-step HR/Finance
/// WorkflowDefinition with a ProposedSalary&lt;5000 skip condition on Finance, then submit one request
/// below and one above that threshold), run here at the handler level because this sandbox has no
/// reachable Postgres/Docker to run the real API against. See the Phase 15 roadmap note for that honest
/// substitution -- this proves the same production code paths (SubmitCompensationChangeRequestCommandHandler,
/// WorkflowRuntimeService, RuleConditionEvaluator, ApproveCompensationChangeRequestCommandHandler) actually
/// work, just without a live HTTP+Postgres round trip.
/// </summary>
public sealed class CompensationWorkflowRetrofitTests : IDisposable
{
    private const string HrRole = "HR";
    private const string FinanceRole = "Finance";

    private readonly SqliteInMemoryFixture _fixture;
    private readonly WorkflowRuntimeService _workflowRuntime;
    private readonly Guid _subjectEmployeeId;
    private readonly Guid _hrApproverEmployeeId;
    private readonly Guid _financeApproverEmployeeId;

    private static void AssertSuccess(GreenLand.Application.Common.Models.Result result)
    {
        if (result.IsFailure)
            throw new Exception($"{result.FirstError.Code}: {result.FirstError.Message}");
    }

    public CompensationWorkflowRetrofitTests()
    {
        _fixture = new SqliteInMemoryFixture();
        _workflowRuntime = new WorkflowRuntimeService(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, orgUnit, job, position);
        _fixture.DbContext.SaveChanges();

        var subject = Employee.Create(
            "EMP1", PersonName.Create("Sara", "Youssef"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        var hrApproverUser = AppUser.Create("hr.reviewer", "hashed:x", PersonName.Create("Huda", "Rashid"), ContactInfo.Create("hr.reviewer@greenland.local"));
        var hrRole = Role.Create(HrRole, "HR reviewers");
        hrApproverUser.AssignRole(hrRole);
        var hrApprover = Employee.Create(
            "EMP2", PersonName.Create("Huda", "Rashid"), Gender.Female, new DateOnly(1985, 1, 1),
            new DateOnly(2018, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        var financeApproverUser = AppUser.Create("finance.reviewer", "hashed:x", PersonName.Create("Fadi", "Nasser"), ContactInfo.Create("finance.reviewer@greenland.local"));
        var financeRole = Role.Create(FinanceRole, "Finance reviewers");
        financeApproverUser.AssignRole(financeRole);
        var financeApprover = Employee.Create(
            "EMP3", PersonName.Create("Fadi", "Nasser"), Gender.Male, new DateOnly(1983, 1, 1),
            new DateOnly(2017, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        _fixture.DbContext.AddRange(hrRole, financeRole, hrApproverUser, financeApproverUser, subject, hrApprover, financeApprover);
        _fixture.DbContext.SaveChanges();

        hrApprover.LinkUserAccount(hrApproverUser.Id);
        financeApprover.LinkUserAccount(financeApproverUser.Id);
        _fixture.DbContext.Update(hrApprover);
        _fixture.DbContext.Update(financeApprover);
        _fixture.DbContext.SaveChanges();

        var contract = EmploymentContract.Create(
            "C-0001", subject.Id, position.Id, ContractType.Permanent, new DateOnly(2020, 1, 1), null,
            probationMonths: 3, noticePeriodDays: 30, baseSalary: 4000m, allowancesTotal: null, workHoursPerWeek: 40, clauses: null);
        contract.Activate();

        _fixture.DbContext.EmploymentContracts.Add(contract);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _subjectEmployeeId = subject.Id;
        _hrApproverEmployeeId = hrApprover.Id;
        _financeApproverEmployeeId = financeApprover.Id;

        PublishCompensationApprovalWorkflow();
    }

    private void PublishCompensationApprovalWorkflow()
    {
        var definition = WorkflowDefinition.Create("CompensationChangeRequest.Approval", "Compensation Approval", null, "CompensationChangeRequest");

        definition.AddStep(
            1, "HR Review", WorkflowApprovalMode.Sequential, 1, WorkflowApproverSourceType.Role,
            HrRole, null, null, 72, null, WorkflowStepConditionEffect.None);

        definition.AddStep(
            2, "Finance Review", WorkflowApprovalMode.Sequential, 1, WorkflowApproverSourceType.Role,
            FinanceRole, null, null, 72, """{"Field":"ProposedSalary","Operator":"LessThan","Value":5000}""", WorkflowStepConditionEffect.Skip);

        definition.Activate();

        _fixture.DbContext.WorkflowDefinitions.Add(definition);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private Guid CreateDraftRequest(decimal proposedSalary)
    {
        var request = CompensationChangeRequest.Create(
            _subjectEmployeeId, CompensationChangeType.Merit, 4000m, proposedSalary,
            DateOnly.FromDateTime(DateTime.UtcNow), "Annual review", 90m, null);

        _fixture.DbContext.CompensationChangeRequests.Add(request);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return request.Id;
    }

    [Fact]
    public async Task BelowThreshold_AutoSkipsFinance_ApprovedAfterOnlyHrDecision()
    {
        var requestId = CreateDraftRequest(4500m);

        var submitResult = await new SubmitCompensationChangeRequestCommandHandler(_fixture.UnitOfWork, _workflowRuntime)
            .Handle(new SubmitCompensationChangeRequestCommand(requestId), CancellationToken.None);
        AssertSuccess(submitResult);
        _fixture.DbContext.ChangeTracker.Clear(); // each Handle() call below simulates a separate HTTP request against a fresh scoped DbContext.

        var approveResult = await new ApproveCompensationChangeRequestCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _workflowRuntime)
            .Handle(new ApproveCompensationChangeRequestCommand(requestId, _hrApproverEmployeeId, "Approved by HR"), CancellationToken.None);
        AssertSuccess(approveResult);
        _fixture.DbContext.ChangeTracker.Clear();

        var changeRequest = await _fixture.UnitOfWork.Repository<CompensationChangeRequest>().GetByIdAsync(requestId, CancellationToken.None);
        Assert.Equal(CompensationRequestStatus.Approved, changeRequest!.Status);
        Assert.NotNull(changeRequest.ResultingContractId);

        var newContract = await _fixture.UnitOfWork.Repository<EmploymentContract>().GetByIdAsync(changeRequest.ResultingContractId!.Value, CancellationToken.None);
        Assert.Equal(4500m, newContract!.BaseSalary);
        Assert.Equal(ContractStatus.Active, newContract.Status);

        var oldContract = await _fixture.UnitOfWork.Repository<EmploymentContract>().GetByIdAsync(
            _fixture.DbContext.EmploymentContracts.Single(c => c.EmployeeId == _subjectEmployeeId && c.BaseSalary == 4000m).Id, CancellationToken.None);
        Assert.Equal(ContractStatus.Superseded, oldContract!.Status);

        var approvalsResult = await new ListCompensationChangeRequestApprovalsQueryHandler(_fixture.DbContext)
            .Handle(new ListCompensationChangeRequestApprovalsQuery(requestId), CancellationToken.None);
        var approvals = approvalsResult.Value;

        Assert.Single(approvals);
        Assert.Equal("HR Review", approvals[0].Stage);
        Assert.Equal("Approved", approvals[0].Decision);

        var financeStep = _fixture.DbContext.WorkflowStepInstances
            .Join(_fixture.DbContext.WorkflowStepDefinitions, si => si.WorkflowStepDefinitionId, sd => sd.Id, (si, sd) => new { si, sd })
            .Single(x => x.sd.Name == "Finance Review");
        Assert.Equal(WorkflowStepStatus.Skipped, financeStep.si.Status);
    }

    [Fact]
    public async Task AboveThreshold_RequiresBothHrAndFinanceDecisions()
    {
        var requestId = CreateDraftRequest(6000m);

        var submitResult = await new SubmitCompensationChangeRequestCommandHandler(_fixture.UnitOfWork, _workflowRuntime)
            .Handle(new SubmitCompensationChangeRequestCommand(requestId), CancellationToken.None);
        AssertSuccess(submitResult);
        _fixture.DbContext.ChangeTracker.Clear(); // each Handle() call below simulates a separate HTTP request against a fresh scoped DbContext.

        var hrApproveResult = await new ApproveCompensationChangeRequestCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _workflowRuntime)
            .Handle(new ApproveCompensationChangeRequestCommand(requestId, _hrApproverEmployeeId, "Approved by HR"), CancellationToken.None);
        AssertSuccess(hrApproveResult);
        _fixture.DbContext.ChangeTracker.Clear();

        var afterHr = await _fixture.UnitOfWork.Repository<CompensationChangeRequest>().GetByIdAsync(requestId, CancellationToken.None);
        Assert.Equal(CompensationRequestStatus.Pending, afterHr!.Status);
        Assert.Null(afterHr.ResultingContractId);

        // The HR-only approver must not be eligible to also clear the Finance step.
        var hrTriesFinance = await new ApproveCompensationChangeRequestCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _workflowRuntime)
            .Handle(new ApproveCompensationChangeRequestCommand(requestId, _hrApproverEmployeeId, "Trying to clear Finance too"), CancellationToken.None);
        Assert.True(hrTriesFinance.IsFailure);
        Assert.Equal("Workflow.NotEligibleApprover", hrTriesFinance.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        var financeApproveResult = await new ApproveCompensationChangeRequestCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _workflowRuntime)
            .Handle(new ApproveCompensationChangeRequestCommand(requestId, _financeApproverEmployeeId, "Approved by Finance"), CancellationToken.None);
        AssertSuccess(financeApproveResult);
        _fixture.DbContext.ChangeTracker.Clear();

        var changeRequest = await _fixture.UnitOfWork.Repository<CompensationChangeRequest>().GetByIdAsync(requestId, CancellationToken.None);
        Assert.Equal(CompensationRequestStatus.Approved, changeRequest!.Status);

        var newContract = await _fixture.UnitOfWork.Repository<EmploymentContract>().GetByIdAsync(changeRequest.ResultingContractId!.Value, CancellationToken.None);
        Assert.Equal(6000m, newContract!.BaseSalary);

        var approvalsResult = await new ListCompensationChangeRequestApprovalsQueryHandler(_fixture.DbContext)
            .Handle(new ListCompensationChangeRequestApprovalsQuery(requestId), CancellationToken.None);
        var approvals = approvalsResult.Value;

        Assert.Equal(2, approvals.Count);
        Assert.Contains(approvals, a => a.Stage == "HR Review" && a.Decision == "Approved");
        Assert.Contains(approvals, a => a.Stage == "Finance Review" && a.Decision == "Approved");
    }

    [Fact]
    public async Task Submit_WithNoActiveWorkflowDefinition_FailsWithWorkflowNotConfigured()
    {
        using var freshFixture = new SqliteInMemoryFixture();
        var workflowRuntime = new WorkflowRuntimeService(freshFixture.DbContext, freshFixture.UnitOfWork, new FakeDateTimeProvider());

        var organization = Organization.Create("ORG2", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC2", "Second Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF2", "Nursing");
        var orgUnit = OrgUnit.Create(facility.Id, "OU2", "ER", OrgUnitType.Department);
        var job = Job.Create("ER-RN", "ER Registered Nurse", jobFamily.Id);
        var position = Position.Create("POS2", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        var employee = Employee.Create(
            "EMP9", PersonName.Create("Layla", "Ahmad"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2021, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        freshFixture.DbContext.AddRange(organization, facility, jobFamily, orgUnit, job, position, employee);
        freshFixture.DbContext.SaveChanges();
        freshFixture.DbContext.ChangeTracker.Clear();

        var request = CompensationChangeRequest.Create(
            employee.Id, CompensationChangeType.Merit, 4000m, 4500m, DateOnly.FromDateTime(DateTime.UtcNow), null, null, null);
        freshFixture.DbContext.CompensationChangeRequests.Add(request);
        freshFixture.DbContext.SaveChanges();
        freshFixture.DbContext.ChangeTracker.Clear();

        var result = await new SubmitCompensationChangeRequestCommandHandler(freshFixture.UnitOfWork, workflowRuntime)
            .Handle(new SubmitCompensationChangeRequestCommand(request.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Workflow.NotConfigured", result.FirstError.Code);

        var reloaded = await freshFixture.UnitOfWork.Repository<CompensationChangeRequest>().GetByIdAsync(request.Id, CancellationToken.None);
        Assert.Equal(CompensationRequestStatus.Draft, reloaded!.Status);
    }

    public void Dispose() => _fixture.Dispose();
}
