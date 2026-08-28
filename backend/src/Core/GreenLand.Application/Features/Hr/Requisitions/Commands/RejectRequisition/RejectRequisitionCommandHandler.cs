using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Integration.HrRequisition;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Requisitions.Commands.RejectRequisition;

public sealed class RejectRequisitionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RejectRequisitionCommand, Result>
{
    public async Task<Result> Handle(RejectRequisitionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<RecruitmentRequisition>();

        var requisition = await repository.GetByIdAsync(request.RequisitionId, cancellationToken);

        if (requisition is null)
            return Result.Failure(Error.NotFound("Requisition.NotFound", $"Requisition '{request.RequisitionId}' was not found."));

        if (requisition.Status != RequisitionStatus.PendingApproval || requisition.CurrentApprovalStage is null)
            return Result.Failure(Error.Conflict("Requisition.NotPendingApproval", "This requisition is not awaiting approval."));

        if (await RequisitionWorkflowRoutingGuard.IsRoutedThroughPlatformAsync(dbContext, requisition.Id, cancellationToken))
            return Result.Failure(Error.Conflict(
                "Requisition.RoutedThroughWorkflowPlatform",
                "This requisition is being routed through the approval workflow platform. Decide it from your workflow tasks instead."));

        var approverExists = await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverId, cancellationToken) is not null;

        if (!approverExists)
            return Result.Failure(Error.Validation("Requisition.InvalidApprover", "The specified approver does not exist."));

        var stage = requisition.CurrentApprovalStage.Value;

        requisition.Reject();
        repository.Update(requisition);

        var approval = RequisitionApproval.Create(
            requisition.Id, stage, request.ApproverId, ApprovalDecision.Rejected, request.Comments, dateTimeProvider.UtcNow);

        await unitOfWork.Repository<RequisitionApproval>().AddAsync(approval, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
