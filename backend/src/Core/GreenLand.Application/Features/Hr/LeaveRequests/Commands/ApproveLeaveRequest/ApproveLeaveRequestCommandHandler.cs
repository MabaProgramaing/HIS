using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Attendance;
using GreenLand.Application.Features.Hr.LeaveBalances;
using GreenLand.Application.Features.Workflow.Integration.HrLeave;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.LeaveRequests.Commands.ApproveLeaveRequest;

/// <summary>
/// Advances a <see cref="LeaveRequest"/> through its chain (Manager Review, then HR Review only when the
/// matched policy required it -- both snapshotted at submission). Once it reaches
/// <see cref="LeaveRequestStatus.Approved"/>, the reserved balance converts to Consumption in the same
/// transaction, and the Attendance Engine re-runs for every date the leave covers so a day already marked
/// absent (or awaiting punches) picks up the new approved-leave status immediately.
/// </summary>
public sealed class ApproveLeaveRequestCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider, INotificationService notificationService)
    : IRequestHandler<ApproveLeaveRequestCommand, Result>
{
    public async Task<Result> Handle(ApproveLeaveRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<LeaveRequest>();
        var leaveRequest = await repository.GetByIdAsync(request.LeaveRequestId, cancellationToken);

        if (leaveRequest is null)
            return Result.Failure(Error.NotFound("LeaveRequest.NotFound", $"Leave request '{request.LeaveRequestId}' was not found."));

        if (leaveRequest.Status != LeaveRequestStatus.Pending || leaveRequest.CurrentStage is null)
            return Result.Failure(Error.Conflict("LeaveRequest.NotPendingApproval", "This request is not awaiting approval."));

        // Once the shared workflow platform has actually started an instance for this request, it owns
        // the decision until a terminal outcome comes back through ApplyLeaveWorkflowOutcomeHandler (which
        // calls this same handler directly -- by then the instance is terminal and this check passes).
        // A direct decision here while the platform instance is still active would leave its task orphaned.
        if (await LeaveWorkflowRoutingGuard.IsRoutedThroughPlatformAsync(dbContext, leaveRequest.Id, cancellationToken))
            return Result.Failure(Error.Conflict(
                "LeaveRequest.RoutedThroughWorkflowPlatform",
                "This request is being routed through the approval workflow platform. Decide it from your workflow tasks instead."));

        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverId, cancellationToken) is null)
            return Result.Failure(Error.Validation("LeaveRequest.InvalidApprover", "The specified approver does not exist."));

        if (request.ApproverId == leaveRequest.EmployeeId)
            return Result.Failure(Error.Forbidden("LeaveRequest.CannotApproveOwnRequest", "You cannot approve your own leave request."));

        var stage = leaveRequest.CurrentStage.Value;
        var now = dateTimeProvider.UtcNow;

        // Only the transition that actually reaches Approved needs the payroll-lock check -- an
        // intermediate stage advance (Manager Review clearing into HR Review) does not yet touch anything
        // payroll has already paid out.
        var reachesFinalApproval = stage != LeaveRequestApprovalStage.ManagerReview || !leaveRequest.RequiresHrApproval;

        if (reachesFinalApproval && await IsPayrollPeriodLockedAsync(leaveRequest, cancellationToken))
        {
            return Result.Failure(Error.Conflict(
                "LeaveRequest.PayrollPeriodLocked",
                "This leave request falls within a payroll period that has already been locked or posted, and can no longer be approved."));
        }

        leaveRequest.AdvanceApproval();
        repository.Update(leaveRequest);

        var approval = LeaveRequestApproval.Create(leaveRequest.Id, stage, request.ApproverId, ApprovalDecision.Approved, request.Comments, now);
        await unitOfWork.Repository<LeaveRequestApproval>().AddAsync(approval, cancellationToken);

        if (leaveRequest.Status == LeaveRequestStatus.Approved)
        {
            var leaveType = await unitOfWork.Repository<LeaveType>().GetByIdAsync(leaveRequest.LeaveTypeId, cancellationToken);

            if (leaveType is { IsPaid: true } && leaveRequest.TotalDays > 0)
            {
                var (balance, isNew) = await LeaveLedgerPoster.GetOrCreateBalanceAsync(
                    unitOfWork, leaveRequest.EmployeeId, leaveRequest.LeaveTypeId, leaveRequest.StartDate.Year, cancellationToken);

                await LeaveLedgerPoster.PostAsync(
                    unitOfWork, balance, isNew, LeaveLedgerEntryType.Consumption, leaveRequest.TotalDays, leaveRequest.StartDate,
                    "LeaveRequest", leaveRequest.Id, null, cancellationToken);
            }

            // The recalculation loop below reads this request's new Approved status back via a raw
            // dbContext query (AttendanceRecalculationRunner has no access to this unit of work's tracked-
            // but-unsaved changes) -- so the approval must actually be persisted first, the same
            // save-before-reread fix already applied to Phase 5's punch-ingestion handlers.
            await unitOfWork.SaveChangesAsync(cancellationToken);

            for (var date = leaveRequest.StartDate; date <= leaveRequest.EndDate; date = date.AddDays(1))
            {
                var recalcResult = await AttendanceRecalculationRunner.RecalculateAsync(
                    unitOfWork, dbContext, leaveRequest.EmployeeId, date, now, cancellationToken);

                if (recalcResult.IsFailure)
                    return recalcResult;
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        // Only the request's own final Approved status is worth telling the employee about -- an
        // intermediate stage advance (e.g. Manager Review cleared, now awaiting HR Review) is not yet the
        // spec §102 "Leave approved" event.
        if (leaveRequest.Status == LeaveRequestStatus.Approved)
        {
            await notificationService.NotifyAsync(
                leaveRequest.EmployeeId, NotificationType.LeaveApproved, "Leave request approved",
                $"Your leave request from {leaveRequest.StartDate:yyyy-MM-dd} to {leaveRequest.EndDate:yyyy-MM-dd} has been approved.",
                sendEmail: true, "LeaveRequest", leaveRequest.Id, cancellationToken);
        }

        return Result.Success();
    }

    /// <summary>Spec §183 financial period locking: an employee's facility (resolved the same way
    /// <see cref="GreenLand.Application.Features.Hr.PayrollRuns.PayrollCalculationRunner"/> does, via their
    /// current <see cref="Position"/>) is cross-checked against every <see cref="PayrollRun"/> already
    /// <see cref="PayrollRunStatus.Locked"/> or <see cref="PayrollRunStatus.Posted"/> whose pay period
    /// overlaps this request's dates -- a facility-scoped run only blocks its own facility, a company-wide
    /// run (<c>FacilityId == null</c>) blocks everyone.</summary>
    private async Task<bool> IsPayrollPeriodLockedAsync(LeaveRequest leaveRequest, CancellationToken cancellationToken)
    {
        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(leaveRequest.EmployeeId, cancellationToken);
        var position = employee is null ? null : await unitOfWork.Repository<Position>().GetByIdAsync(employee.CurrentPositionId, cancellationToken);
        var facilityId = position?.FacilityId;

        return await dbContext.PayrollRuns.AsNoTracking().AnyAsync(
            r => (r.Status == PayrollRunStatus.Locked || r.Status == PayrollRunStatus.Posted)
                && (r.FacilityId == null || r.FacilityId == facilityId)
                && r.PayPeriodStart <= leaveRequest.EndDate && r.PayPeriodEnd >= leaveRequest.StartDate,
            cancellationToken);
    }
}
