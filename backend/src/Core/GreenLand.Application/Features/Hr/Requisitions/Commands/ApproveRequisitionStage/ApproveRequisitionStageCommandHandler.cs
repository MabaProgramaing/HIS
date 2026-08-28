using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Integration.HrRequisition;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Requisitions.Commands.ApproveRequisitionStage;

/// <summary>
/// Advances a requisition's approval chain by one stage (Department Manager → HR → Finance → Executive,
/// spec §11). When the executive stage clears, this also performs "Headcount Validation" by re-checking
/// that the position the requisition targets is still vacant -- it could have been filled or frozen by
/// another process while the requisition was moving through approval.
/// </summary>
public sealed class ApproveRequisitionStageCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ApproveRequisitionStageCommand, Result>
{
    public async Task<Result> Handle(ApproveRequisitionStageCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<RecruitmentRequisition>();

        var requisition = await repository.GetByIdAsync(request.RequisitionId, cancellationToken);

        if (requisition is null)
            return Result.Failure(Error.NotFound("Requisition.NotFound", $"Requisition '{request.RequisitionId}' was not found."));

        if (requisition.Status != RequisitionStatus.PendingApproval || requisition.CurrentApprovalStage is null)
            return Result.Failure(Error.Conflict("Requisition.NotPendingApproval", "This requisition is not awaiting approval."));

        // Once the shared workflow platform has actually started an instance for this requisition, it owns
        // the decision until a terminal outcome comes back through ApplyRequisitionWorkflowOutcomeHandler
        // (which calls this same handler directly -- by then the instance is terminal and this check passes).
        if (await RequisitionWorkflowRoutingGuard.IsRoutedThroughPlatformAsync(dbContext, requisition.Id, cancellationToken))
            return Result.Failure(Error.Conflict(
                "Requisition.RoutedThroughWorkflowPlatform",
                "This requisition is being routed through the approval workflow platform. Decide it from your workflow tasks instead."));

        var approverExists = await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverId, cancellationToken) is not null;

        if (!approverExists)
            return Result.Failure(Error.Validation("Requisition.InvalidApprover", "The specified approver does not exist."));

        var stage = requisition.CurrentApprovalStage.Value;

        if (stage == RequisitionApprovalStage.Executive)
        {
            var positionRepository = unitOfWork.Repository<Position>();
            var position = await positionRepository.GetByIdAsync(requisition.PositionId, cancellationToken);

            if (position is null || position.Status != PositionStatus.Vacant)
                return Result.Failure(Error.Conflict("Requisition.PositionNoLongerVacant", "The requisitioned position is no longer vacant."));
        }

        requisition.AdvanceApproval();
        repository.Update(requisition);

        var approval = RequisitionApproval.Create(
            requisition.Id, stage, request.ApproverId, ApprovalDecision.Approved, request.Comments, dateTimeProvider.UtcNow);

        await unitOfWork.Repository<RequisitionApproval>().AddAsync(approval, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
