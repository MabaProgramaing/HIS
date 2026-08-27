using GreenLand.Application.Features.Hr.CompensationManagement.Commands.ApproveCompensationChangeRequest;
using GreenLand.Application.Features.Hr.CompensationManagement.Commands.SubmitCompensationChangeRequest;
using GreenLand.Application.Features.Hr.Workflows.Runtime;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Workflows;

/// <summary>
/// Spec §178 maker-checker: a workflow requester can never decide their own step, regardless of how they
/// resolved into the approver pool. Exercised against the real <see cref="CompensationChangeRequest"/>
/// Role-sourced workflow (the same shape <see cref="GreenLand.Application.Tests.Features.Hr.CompensationManagement.CompensationWorkflowRetrofitTests"/>
/// already sets up) with a subject employee who also happens to hold the approving role -- the exact
/// scenario this task's live-API smoke test describes.
/// </summary>
public sealed class WorkflowMakerCheckerTests : IDisposable
{
    private const string HrRole = "HR";

    private readonly SqliteInMemoryFixture _fixture;
    private readonly WorkflowRuntimeService _workflowRuntime;
    private readonly Guid _subjectEmployeeId;
    private readonly Guid _genuineApproverEmployeeId;

    private static void AssertSuccess(GreenLand.Application.Common.Models.Result result)
    {
        if (result.IsFailure)
            throw new Exception($"{result.FirstError.Code}: {result.FirstError.Message}");
    }

    public WorkflowMakerCheckerTests()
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

        var hrRole = Role.Create(HrRole, "HR reviewers");

        // The subject is the employee the compensation change is ABOUT (and therefore the workflow's
        // RequesterEmployeeId, per SubmitCompensationChangeRequestCommandHandler) but ALSO holds the HR
        // role that this workflow's single step resolves its approver pool from -- the maker-checker edge
        // case this guard exists for.
        var subjectUser = AppUser.Create("sara.subject", "hashed:x", PersonName.Create("Sara", "Youssef"), ContactInfo.Create("sara.subject@greenland.local"));
        subjectUser.AssignRole(hrRole);
        var subject = Employee.Create(
            "EMP1", PersonName.Create("Sara", "Youssef"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        var genuineApproverUser = AppUser.Create("huda.approver", "hashed:x", PersonName.Create("Huda", "Rashid"), ContactInfo.Create("huda.approver@greenland.local"));
        genuineApproverUser.AssignRole(hrRole);
        var genuineApprover = Employee.Create(
            "EMP2", PersonName.Create("Huda", "Rashid"), Gender.Female, new DateOnly(1985, 1, 1),
            new DateOnly(2018, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        _fixture.DbContext.AddRange(hrRole, subjectUser, genuineApproverUser, subject, genuineApprover);
        _fixture.DbContext.SaveChanges();

        subject.LinkUserAccount(subjectUser.Id);
        genuineApprover.LinkUserAccount(genuineApproverUser.Id);
        _fixture.DbContext.Update(subject);
        _fixture.DbContext.Update(genuineApprover);
        _fixture.DbContext.SaveChanges();

        var contract = EmploymentContract.Create(
            "C-0001", subject.Id, position.Id, ContractType.Permanent, new DateOnly(2020, 1, 1), null,
            probationMonths: 3, noticePeriodDays: 30, baseSalary: 4000m, allowancesTotal: null, workHoursPerWeek: 40, clauses: null);
        contract.Activate();

        _fixture.DbContext.EmploymentContracts.Add(contract);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _subjectEmployeeId = subject.Id;
        _genuineApproverEmployeeId = genuineApprover.Id;

        var definition = WorkflowDefinition.Create("CompensationChangeRequest.Approval", "Compensation Approval", null, "CompensationChangeRequest");
        definition.AddStep(1, "HR Review", WorkflowApprovalMode.Sequential, 1, WorkflowApproverSourceType.Role, HrRole, null, null, 72, null, WorkflowStepConditionEffect.None);
        definition.Activate();

        _fixture.DbContext.WorkflowDefinitions.Add(definition);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Guid> SubmitDraftRequestAsync()
    {
        var request = CompensationChangeRequest.Create(
            _subjectEmployeeId, CompensationChangeType.Merit, 4000m, 4500m,
            DateOnly.FromDateTime(DateTime.UtcNow), "Annual review", 90m, null);

        _fixture.DbContext.CompensationChangeRequests.Add(request);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var submitResult = await new SubmitCompensationChangeRequestCommandHandler(_fixture.UnitOfWork, _workflowRuntime)
            .Handle(new SubmitCompensationChangeRequestCommand(request.Id), CancellationToken.None);
        AssertSuccess(submitResult);
        _fixture.DbContext.ChangeTracker.Clear();

        return request.Id;
    }

    [Fact]
    public async Task Requester_TriesToApproveOwnRequest_IsRejectedAsIneligible()
    {
        var requestId = await SubmitDraftRequestAsync();

        var selfApproveResult = await new ApproveCompensationChangeRequestCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _workflowRuntime)
            .Handle(new ApproveCompensationChangeRequestCommand(requestId, _subjectEmployeeId, "Approving my own raise"), CancellationToken.None);

        Assert.True(selfApproveResult.IsFailure);
        Assert.Equal("Workflow.NotEligibleApprover", selfApproveResult.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        var stillPending = await _fixture.UnitOfWork.Repository<CompensationChangeRequest>().GetByIdAsync(requestId, CancellationToken.None);
        Assert.Equal(CompensationRequestStatus.Pending, stillPending!.Status);
    }

    [Fact]
    public async Task GenuineDifferentApprover_CanStillApprove()
    {
        var requestId = await SubmitDraftRequestAsync();

        var approveResult = await new ApproveCompensationChangeRequestCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _workflowRuntime)
            .Handle(new ApproveCompensationChangeRequestCommand(requestId, _genuineApproverEmployeeId, "Approved by HR"), CancellationToken.None);

        AssertSuccess(approveResult);
        _fixture.DbContext.ChangeTracker.Clear();

        var changeRequest = await _fixture.UnitOfWork.Repository<CompensationChangeRequest>().GetByIdAsync(requestId, CancellationToken.None);
        Assert.Equal(CompensationRequestStatus.Approved, changeRequest!.Status);
        Assert.NotNull(changeRequest.ResultingContractId);
    }

    public void Dispose() => _fixture.Dispose();
}
