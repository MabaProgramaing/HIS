using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveBalances;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.LeaveRequests.Commands.CancelLeaveRequest;

/// <summary>
/// Withdraws a request while Pending or while Approved-but-not-yet-started (guard-then-fail checked here,
/// then re-checked as a backstop by <see cref="LeaveRequest.Cancel"/> itself). A still-Pending request's
/// reservation is released outright; an already-Approved request's consumption is returned via an
/// <see cref="LeaveLedgerEntryType.Adjustment"/> entry, since it was already converted from Reservation to
/// Consumption at approval time and there is nothing left in the Reserved bucket to release.
/// </summary>
public sealed class CancelLeaveRequestCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CancelLeaveRequestCommand, Result>
{
    public async Task<Result> Handle(CancelLeaveRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<LeaveRequest>();
        var leaveRequest = await repository.GetByIdAsync(request.LeaveRequestId, cancellationToken);

        if (leaveRequest is null)
            return Result.Failure(Error.NotFound("LeaveRequest.NotFound", $"Leave request '{request.LeaveRequestId}' was not found."));

        var now = dateTimeProvider.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var wasPending = leaveRequest.Status == LeaveRequestStatus.Pending;
        var wasApproved = leaveRequest.Status == LeaveRequestStatus.Approved;

        var canCancel = leaveRequest.Status is LeaveRequestStatus.Draft or LeaveRequestStatus.Pending
            || (wasApproved && today < leaveRequest.StartDate);

        if (!canCancel)
            return Result.Failure(Error.Conflict("LeaveRequest.CannotCancel", "This request can no longer be cancelled."));

        var totalDays = leaveRequest.TotalDays;

        leaveRequest.Cancel(now, request.Reason);
        repository.Update(leaveRequest);

        var leaveType = await unitOfWork.Repository<LeaveType>().GetByIdAsync(leaveRequest.LeaveTypeId, cancellationToken);

        if (leaveType is { IsPaid: true } && totalDays > 0 && (wasPending || wasApproved))
        {
            var (balance, isNew) = await LeaveLedgerPoster.GetOrCreateBalanceAsync(
                unitOfWork, leaveRequest.EmployeeId, leaveRequest.LeaveTypeId, leaveRequest.StartDate.Year, cancellationToken);

            if (wasPending)
            {
                await LeaveLedgerPoster.PostAsync(
                    unitOfWork, balance, isNew, LeaveLedgerEntryType.ReservationRelease, totalDays, today,
                    "LeaveRequest", leaveRequest.Id, "Reservation released due to cancellation.", cancellationToken);
            }
            else
            {
                await LeaveLedgerPoster.PostAsync(
                    unitOfWork, balance, isNew, LeaveLedgerEntryType.Adjustment, totalDays, today,
                    "LeaveRequest", leaveRequest.Id, "Consumed days returned due to cancellation before the leave started.", cancellationToken);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
