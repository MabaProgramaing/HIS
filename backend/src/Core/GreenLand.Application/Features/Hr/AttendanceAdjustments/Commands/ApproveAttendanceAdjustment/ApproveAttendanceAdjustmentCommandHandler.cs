using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Attendance;
using GreenLand.Application.Features.Workflow.Integration.HrAttendanceAdjustment;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.AttendanceAdjustments.Commands.ApproveAttendanceAdjustment;

/// <summary>
/// Advances an attendance adjustment through its 2-stage chain (Manager Review -&gt; HR Review, spec §35).
/// Once HR clears it, the requested check-in/out overlays the target <see cref="AttendanceRecord"/> and the
/// Attendance Engine re-runs for that day in the same transaction -- the request being Applied and the
/// record actually reflecting it are never out of sync. The original raw punches are never touched.
/// </summary>
public sealed class ApproveAttendanceAdjustmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ApproveAttendanceAdjustmentCommand, Result>
{
    public async Task<Result> Handle(ApproveAttendanceAdjustmentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<AttendanceAdjustmentRequest>();
        var adjustment = await repository.GetByIdAsync(request.AttendanceAdjustmentRequestId, cancellationToken);

        if (adjustment is null)
            return Result.Failure(Error.NotFound(
                "AttendanceAdjustmentRequest.NotFound", $"Attendance adjustment request '{request.AttendanceAdjustmentRequestId}' was not found."));

        if (adjustment.Status != AttendanceAdjustmentStatus.Pending || adjustment.CurrentStage is null)
            return Result.Failure(Error.Conflict("AttendanceAdjustmentRequest.NotPendingApproval", "This request is not awaiting approval."));

        // Once the shared workflow platform has actually started an instance for this request, it owns the
        // decision until a terminal outcome comes back through ApplyAttendanceAdjustmentWorkflowOutcomeHandler
        // (which calls this same handler directly -- by then the instance is terminal and this check passes).
        if (await AttendanceAdjustmentWorkflowRoutingGuard.IsRoutedThroughPlatformAsync(dbContext, adjustment.Id, cancellationToken))
            return Result.Failure(Error.Conflict(
                "AttendanceAdjustmentRequest.RoutedThroughWorkflowPlatform",
                "This request is being routed through the approval workflow platform. Decide it from your workflow tasks instead."));

        var approverExists = await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverId, cancellationToken) is not null;

        if (!approverExists)
            return Result.Failure(Error.Validation("AttendanceAdjustmentRequest.InvalidApprover", "The specified approver does not exist."));

        if (request.ApproverId == adjustment.EmployeeId)
            return Result.Failure(Error.Forbidden("AttendanceAdjustmentRequest.CannotApproveOwnRequest", "You cannot approve your own attendance adjustment request."));

        var stage = adjustment.CurrentStage.Value;
        var now = dateTimeProvider.UtcNow;

        adjustment.AdvanceApproval();
        repository.Update(adjustment);

        var approval = AttendanceAdjustmentApproval.Create(adjustment.Id, stage, request.ApproverId, ApprovalDecision.Approved, request.Comments, now);
        await unitOfWork.Repository<AttendanceAdjustmentApproval>().AddAsync(approval, cancellationToken);

        if (adjustment.Status == AttendanceAdjustmentStatus.Applied)
        {
            var recalcResult = await AttendanceRecalculationRunner.RecalculateAsync(
                unitOfWork, dbContext, adjustment.EmployeeId, adjustment.AttendanceDate, now, cancellationToken,
                adjustment.RequestedCheckInAt, adjustment.RequestedCheckOutAt);

            if (recalcResult.IsFailure)
                return recalcResult;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
