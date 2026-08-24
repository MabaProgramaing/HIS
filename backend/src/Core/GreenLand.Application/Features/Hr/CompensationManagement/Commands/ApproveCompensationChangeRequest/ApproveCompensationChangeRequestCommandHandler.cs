using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Contracts.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.ApproveCompensationChangeRequest;

/// <summary>
/// Clearing the final approval stage (Finance) both approves the request and creates the resulting
/// <see cref="EmploymentContract"/> revision in the same transaction -- the same "clearing the final stage
/// both approves and creates the real outcome" shape <c>ApprovePrivilegeRequestCommandHandler</c> already
/// established in Phase 4 for <see cref="PrivilegeHistory"/>. Reuses Phase 2's version/supersede pattern
/// (<see cref="EmploymentContract.Create"/> + immediate <see cref="EmploymentContract.Activate"/> +
/// <see cref="EmploymentContract.MarkSuperseded"/> on the prior contract) rather than duplicating
/// contract-revision logic.
/// </summary>
public sealed class ApproveCompensationChangeRequestCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ApproveCompensationChangeRequestCommand, Result>
{
    public async Task<Result> Handle(ApproveCompensationChangeRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CompensationChangeRequest>();
        var changeRequest = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (changeRequest is null)
            return Result.Failure(Error.NotFound("CompensationChangeRequest.NotFound", $"Compensation change request '{request.Id}' was not found."));

        if (changeRequest.Status != CompensationRequestStatus.Pending || changeRequest.CurrentStage is null)
            return Result.Failure(Error.Conflict("CompensationChangeRequest.NotPendingApproval", "This request is not awaiting approval."));

        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverId, cancellationToken) is null)
            return Result.Failure(Error.Validation("CompensationChangeRequest.InvalidApprover", "The specified approver does not exist."));

        var stage = changeRequest.CurrentStage.Value;
        var now = dateTimeProvider.UtcNow;

        changeRequest.AdvanceApproval();
        repository.Update(changeRequest);

        var approval = CompensationChangeRequestApproval.Create(changeRequest.Id, stage, request.ApproverId, ApprovalDecision.Approved, request.Comments, now);
        await unitOfWork.Repository<CompensationChangeRequestApproval>().AddAsync(approval, cancellationToken);

        if (changeRequest.Status == CompensationRequestStatus.Approved)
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
            repository.Update(changeRequest);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
