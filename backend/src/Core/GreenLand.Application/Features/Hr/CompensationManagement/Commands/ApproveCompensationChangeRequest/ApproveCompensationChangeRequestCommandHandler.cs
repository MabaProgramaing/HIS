using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Contracts.Specifications;
using GreenLand.Application.Features.Hr.Workflows.Runtime;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.ApproveCompensationChangeRequest;

/// <summary>
/// Routing (whose turn it is, quorum, conditional skip/auto-decide) is <c>IWorkflowRuntime.DecideAsync</c>'s
/// job now, not this handler's -- see the class doc on <see cref="CompensationChangeRequest"/>. This
/// handler only interprets the <see cref="WorkflowDecisionOutcome"/> it gets back: on
/// <see cref="WorkflowDecisionOutcome.Approved"/> it performs the entity-specific "what does final
/// approval actually DO" work this module has always owned -- creating the resulting
/// <see cref="EmploymentContract"/> revision in the same transaction (the same "clearing the final stage
/// both approves and creates the real outcome" shape <c>ApprovePrivilegeRequestCommandHandler</c>
/// established in Phase 4). A workflow step can itself resolve to Rejected/ReturnedForModification even off
/// an "Approved" human decision (e.g. a later step's AutoReject condition fires during advance), so every
/// outcome is handled here, not just the two an "Approve" action might naively expect.
/// </summary>
public sealed class ApproveCompensationChangeRequestCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IWorkflowRuntime workflowRuntime)
    : IRequestHandler<ApproveCompensationChangeRequestCommand, Result>
{
    public async Task<Result> Handle(ApproveCompensationChangeRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CompensationChangeRequest>();
        var changeRequest = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (changeRequest is null)
            return Result.Failure(Error.NotFound("CompensationChangeRequest.NotFound", $"Compensation change request '{request.Id}' was not found."));

        if (changeRequest.Status != CompensationRequestStatus.Pending)
            return Result.Failure(Error.Conflict("CompensationChangeRequest.NotPendingApproval", "This request is not awaiting approval."));

        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverId, cancellationToken) is null)
            return Result.Failure(Error.Validation("CompensationChangeRequest.InvalidApprover", "The specified approver does not exist."));

        var workflowInstanceId = await dbContext.WorkflowInstances.AsNoTracking()
            .Where(i => i.EntityType == "CompensationChangeRequest" && i.EntityId == changeRequest.Id && i.Status == WorkflowInstanceStatus.Running)
            .Select(i => (Guid?)i.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (workflowInstanceId is null)
            return Result.Failure(Error.Conflict("Workflow.NotRunning", "This request has no running workflow instance."));

        var decisionResult = await workflowRuntime.DecideAsync(
            workflowInstanceId.Value, request.ApproverId, WorkflowStepDecisionType.Approved, request.Comments, cancellationToken);

        if (decisionResult.IsFailure)
            return Result.Failure(decisionResult.FirstError);

        switch (decisionResult.Value)
        {
            case WorkflowDecisionOutcome.StillPending:
                break;

            case WorkflowDecisionOutcome.Approved:
            {
                changeRequest.MarkApproved();
                repository.Update(changeRequest);

                var contractResult = await CreateResultingContractAsync(changeRequest, cancellationToken);

                if (contractResult.IsFailure)
                    return contractResult;

                break;
            }

            case WorkflowDecisionOutcome.Rejected:
                changeRequest.MarkRejected(request.Comments);
                repository.Update(changeRequest);
                break;

            case WorkflowDecisionOutcome.ReturnedForModification:
                changeRequest.MarkReturnedForModification(request.Comments);
                repository.Update(changeRequest);
                break;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    /// <summary>Reuses Phase 2's version/supersede pattern (<see cref="EmploymentContract.Create"/> + immediate
    /// <see cref="EmploymentContract.Activate"/> + <see cref="EmploymentContract.MarkSuperseded"/> on the prior
    /// contract) rather than duplicating contract-revision logic.</summary>
    private async Task<Result> CreateResultingContractAsync(CompensationChangeRequest changeRequest, CancellationToken cancellationToken)
    {
        var contractRepository = unitOfWork.Repository<EmploymentContract>();

        var activeContract = await dbContext.EmploymentContracts.AsNoTracking()
            .Where(c => c.EmployeeId == changeRequest.EmployeeId && c.Status == ContractStatus.Active)
            .OrderByDescending(c => c.StartDate)
            .FirstOrDefaultAsync(cancellationToken);

        if (activeContract is null)
            return Result.Failure(Error.Conflict("Contract.NoActiveContract", "This employee no longer has an active contract to revise."));

        var newContractNumber = $"{activeContract.ContractNumber}-R{activeContract.Version + 1}";

        if (await contractRepository.FirstOrDefaultAsync(new ContractByNumberSpec(newContractNumber), cancellationToken) is not null)
        {
            var candidate = $"{newContractNumber}-{changeRequest.Id:N}";
            newContractNumber = candidate.Length > 64 ? candidate[..64] : candidate;
        }

        var newContract = EmploymentContract.Create(
            newContractNumber,
            activeContract.EmployeeId,
            activeContract.PositionId,
            activeContract.ContractType,
            activeContract.StartDate,
            activeContract.EndDate,
            activeContract.ProbationMonths,
            activeContract.NoticePeriodDays,
            changeRequest.ProposedSalary,
            activeContract.AllowancesTotal,
            activeContract.WorkHoursPerWeek,
            activeContract.Clauses,
            activeContract.Version + 1,
            activeContract.Id,
            ContractRevisionType.Amendment,
            salaryStepId: null);

        newContract.Activate();

        var trackedActiveContract = await contractRepository.GetByIdAsync(activeContract.Id, cancellationToken);
        trackedActiveContract!.MarkSuperseded();
        contractRepository.Update(trackedActiveContract);

        await contractRepository.AddAsync(newContract, cancellationToken);

        changeRequest.LinkResultingContract(newContract.Id);
        unitOfWork.Repository<CompensationChangeRequest>().Update(changeRequest);

        return Result.Success();
    }
}
