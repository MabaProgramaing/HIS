using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Contracts.Specifications;
using GreenLand.Application.Features.Workflow.Integration.HrCompensation;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.ApproveCompensationChangeRequest;

/// <summary>
/// Applies the final business effect of an approval -- creating the resulting <see cref="EmploymentContract"/>
/// revision in the same transaction (the same "clearing the final stage both approves and creates the real
/// outcome" shape <c>ApprovePrivilegeRequestCommandHandler</c> established) -- exactly the same "pure
/// business-effect applier" role <c>ApproveLeaveRequestCommandHandler</c> plays for leave. Called either
/// directly by HR/manager screens when no platform instance is routing the decision, or by
/// <c>ApplyCompensationWorkflowOutcomeHandler</c> once the shared workflow platform's instance completes with
/// an <c>Approved</c> decision (see the class doc on <see cref="CompensationChangeRequest"/>).
/// </summary>
public sealed class ApproveCompensationChangeRequestCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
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

        // Once the shared workflow platform has actually started an instance for this request, it owns the
        // decision until a terminal outcome comes back through ApplyCompensationWorkflowOutcomeHandler (which
        // calls this same handler directly -- by then the instance is terminal and this check passes).
        if (await CompensationWorkflowRoutingGuard.IsRoutedThroughPlatformAsync(dbContext, changeRequest.Id, cancellationToken))
            return Result.Failure(Error.Conflict(
                "CompensationChangeRequest.RoutedThroughWorkflowPlatform",
                "This request is being routed through the approval workflow platform. Decide it from your workflow tasks instead."));

        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverId, cancellationToken) is null)
            return Result.Failure(Error.Validation("CompensationChangeRequest.InvalidApprover", "The specified approver does not exist."));

        changeRequest.MarkApproved();
        repository.Update(changeRequest);

        var contractResult = await CreateResultingContractAsync(changeRequest, cancellationToken);

        if (contractResult.IsFailure)
            return contractResult;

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
            salaryStepId: null,
            currency: activeContract.Currency);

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
