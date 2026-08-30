using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Integration.HrCompensation;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.RejectCompensationChangeRequest;

/// <summary>Applies the final business effect of a rejection -- see the class doc on
/// <see cref="ApproveCompensationChangeRequest.ApproveCompensationChangeRequestCommandHandler"/> for the
/// direct-vs-platform-outcome calling shape this mirrors.</summary>
public sealed class RejectCompensationChangeRequestCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RejectCompensationChangeRequestCommand, Result>
{
    public async Task<Result> Handle(RejectCompensationChangeRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CompensationChangeRequest>();
        var changeRequest = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (changeRequest is null)
            return Result.Failure(Error.NotFound("CompensationChangeRequest.NotFound", $"Compensation change request '{request.Id}' was not found."));

        if (changeRequest.Status != CompensationRequestStatus.Pending)
            return Result.Failure(Error.Conflict("CompensationChangeRequest.NotPendingApproval", "This request is not awaiting approval."));

        if (await CompensationWorkflowRoutingGuard.IsRoutedThroughPlatformAsync(dbContext, changeRequest.Id, cancellationToken))
            return Result.Failure(Error.Conflict(
                "CompensationChangeRequest.RoutedThroughWorkflowPlatform",
                "This request is being routed through the approval workflow platform. Decide it from your workflow tasks instead."));

        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverId, cancellationToken) is null)
            return Result.Failure(Error.Validation("CompensationChangeRequest.InvalidApprover", "The specified approver does not exist."));

        changeRequest.MarkRejected(request.Reason);
        repository.Update(changeRequest);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
