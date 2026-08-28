using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Integration.HrAttendanceAdjustment;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.AttendanceAdjustments.Commands.RejectAttendanceAdjustment;

public sealed class RejectAttendanceAdjustmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RejectAttendanceAdjustmentCommand, Result>
{
    public async Task<Result> Handle(RejectAttendanceAdjustmentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<AttendanceAdjustmentRequest>();
        var adjustment = await repository.GetByIdAsync(request.AttendanceAdjustmentRequestId, cancellationToken);

        if (adjustment is null)
            return Result.Failure(Error.NotFound(
                "AttendanceAdjustmentRequest.NotFound", $"Attendance adjustment request '{request.AttendanceAdjustmentRequestId}' was not found."));

        if (adjustment.Status != AttendanceAdjustmentStatus.Pending || adjustment.CurrentStage is null)
            return Result.Failure(Error.Conflict("AttendanceAdjustmentRequest.NotPendingApproval", "This request is not awaiting approval."));

        if (await AttendanceAdjustmentWorkflowRoutingGuard.IsRoutedThroughPlatformAsync(dbContext, adjustment.Id, cancellationToken))
            return Result.Failure(Error.Conflict(
                "AttendanceAdjustmentRequest.RoutedThroughWorkflowPlatform",
                "This request is being routed through the approval workflow platform. Decide it from your workflow tasks instead."));

        var approverExists = await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverId, cancellationToken) is not null;

        if (!approverExists)
            return Result.Failure(Error.Validation("AttendanceAdjustmentRequest.InvalidApprover", "The specified approver does not exist."));

        if (request.ApproverId == adjustment.EmployeeId)
            return Result.Failure(Error.Forbidden("AttendanceAdjustmentRequest.CannotApproveOwnRequest", "You cannot reject your own attendance adjustment request."));

        var stage = adjustment.CurrentStage.Value;

        adjustment.Reject();
        repository.Update(adjustment);

        var approval = AttendanceAdjustmentApproval.Create(
            adjustment.Id, stage, request.ApproverId, ApprovalDecision.Rejected, request.Comments, dateTimeProvider.UtcNow);

        await unitOfWork.Repository<AttendanceAdjustmentApproval>().AddAsync(approval, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
