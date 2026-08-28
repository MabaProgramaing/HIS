using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveBalances;
using GreenLand.Application.Features.Workflow.Integration.HrLeave;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.LeaveRequests.Commands.RejectLeaveRequest;

public sealed class RejectLeaveRequestCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider, INotificationService notificationService)
    : IRequestHandler<RejectLeaveRequestCommand, Result>
{
    public async Task<Result> Handle(RejectLeaveRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<LeaveRequest>();
        var leaveRequest = await repository.GetByIdAsync(request.LeaveRequestId, cancellationToken);

        if (leaveRequest is null)
            return Result.Failure(Error.NotFound("LeaveRequest.NotFound", $"Leave request '{request.LeaveRequestId}' was not found."));

        if (leaveRequest.Status != LeaveRequestStatus.Pending || leaveRequest.CurrentStage is null)
            return Result.Failure(Error.Conflict("LeaveRequest.NotPendingApproval", "This request is not awaiting approval."));

        // See ApproveLeaveRequestCommandHandler for why this check exists: it must pass for
        // ApplyLeaveWorkflowOutcomeHandler's own call (the instance is already terminal by then) while
        // blocking a direct decision while the platform instance is still active.
        if (await LeaveWorkflowRoutingGuard.IsRoutedThroughPlatformAsync(dbContext, leaveRequest.Id, cancellationToken))
            return Result.Failure(Error.Conflict(
                "LeaveRequest.RoutedThroughWorkflowPlatform",
                "This request is being routed through the approval workflow platform. Decide it from your workflow tasks instead."));

        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverId, cancellationToken) is null)
            return Result.Failure(Error.Validation("LeaveRequest.InvalidApprover", "The specified approver does not exist."));

        if (request.ApproverId == leaveRequest.EmployeeId)
            return Result.Failure(Error.Forbidden("LeaveRequest.CannotApproveOwnRequest", "You cannot reject your own leave request."));

        var stage = leaveRequest.CurrentStage.Value;
        var now = dateTimeProvider.UtcNow;
        var totalDays = leaveRequest.TotalDays;

        leaveRequest.Reject(request.Reason);
        repository.Update(leaveRequest);

        var approval = LeaveRequestApproval.Create(leaveRequest.Id, stage, request.ApproverId, ApprovalDecision.Rejected, request.Reason, now);
        await unitOfWork.Repository<LeaveRequestApproval>().AddAsync(approval, cancellationToken);

        var leaveType = await unitOfWork.Repository<LeaveType>().GetByIdAsync(leaveRequest.LeaveTypeId, cancellationToken);

        if (leaveType is { IsPaid: true } && totalDays > 0)
        {
            var (balance, isNew) = await LeaveLedgerPoster.GetOrCreateBalanceAsync(
                unitOfWork, leaveRequest.EmployeeId, leaveRequest.LeaveTypeId, leaveRequest.StartDate.Year, cancellationToken);

            await LeaveLedgerPoster.PostAsync(
                unitOfWork, balance, isNew, LeaveLedgerEntryType.ReservationRelease, totalDays, DateOnly.FromDateTime(now.UtcDateTime),
                "LeaveRequest", leaveRequest.Id, "Reservation released due to rejection.", cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await notificationService.NotifyAsync(
            leaveRequest.EmployeeId, NotificationType.LeaveRejected, "Leave request rejected",
            $"Your leave request from {leaveRequest.StartDate:yyyy-MM-dd} to {leaveRequest.EndDate:yyyy-MM-dd} has been rejected."
                + (string.IsNullOrWhiteSpace(request.Reason) ? "" : $" Reason: {request.Reason}"),
            sendEmail: true, "LeaveRequest", leaveRequest.Id, cancellationToken);

        return Result.Success();
    }
}
