using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Integration.HrPrivilege;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Privileges.Commands.RejectPrivilegeRequest;

public sealed class RejectPrivilegeRequestCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RejectPrivilegeRequestCommand, Result>
{
    public async Task<Result> Handle(RejectPrivilegeRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PrivilegeRequest>();
        var privilegeRequest = await repository.GetByIdAsync(request.PrivilegeRequestId, cancellationToken);

        if (privilegeRequest is null)
            return Result.Failure(Error.NotFound("PrivilegeRequest.NotFound", $"Privilege request '{request.PrivilegeRequestId}' was not found."));

        if (privilegeRequest.Status != PrivilegeRequestStatus.PendingApproval || privilegeRequest.CurrentApprovalStage is null)
            return Result.Failure(Error.Conflict("PrivilegeRequest.NotPendingApproval", "This request is not awaiting approval."));

        if (await PrivilegeWorkflowRoutingGuard.IsRoutedThroughPlatformAsync(dbContext, privilegeRequest.Id, cancellationToken))
            return Result.Failure(Error.Conflict(
                "PrivilegeRequest.RoutedThroughWorkflowPlatform",
                "This request is being routed through the approval workflow platform. Decide it from your workflow tasks instead."));

        var approverExists = await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverId, cancellationToken) is not null;

        if (!approverExists)
            return Result.Failure(Error.Validation("PrivilegeRequest.InvalidApprover", "The specified approver does not exist."));

        if (request.ApproverId == privilegeRequest.EmployeeId)
            return Result.Failure(Error.Forbidden("PrivilegeRequest.CannotApproveOwnRequest", "You cannot reject your own privilege request."));

        var stage = privilegeRequest.CurrentApprovalStage.Value;

        privilegeRequest.Reject();
        repository.Update(privilegeRequest);

        var approval = PrivilegeApproval.Create(privilegeRequest.Id, stage, request.ApproverId, ApprovalDecision.Rejected, request.Comments, dateTimeProvider.UtcNow);
        await unitOfWork.Repository<PrivilegeApproval>().AddAsync(approval, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
