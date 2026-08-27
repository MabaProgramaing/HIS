using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.AttendanceAdjustments.Commands.ApproveAttendanceAdjustment;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Mss.Approvals;

public sealed record MssApproveAttendanceCorrectionCommand(Guid AttendanceAdjustmentRequestId, string? Comments) : ICommand, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssApproveAttendanceCorrectionCommandHandler(
    ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<MssApproveAttendanceCorrectionCommand, Result>
{
    public async Task<Result> Handle(MssApproveAttendanceCorrectionCommand request, CancellationToken cancellationToken)
    {
        var teamResult = await employeeResolver.ResolveManagerTeamAsync(cancellationToken);

        if (teamResult.IsFailure)
            return Result.Failure(teamResult.FirstError);

        var adjustment = await unitOfWork.Repository<AttendanceAdjustmentRequest>().GetByIdAsync(request.AttendanceAdjustmentRequestId, cancellationToken);

        if (adjustment is null)
        {
            return Result.Failure(Error.NotFound(
                "AttendanceAdjustmentRequest.NotFound", $"Attendance adjustment request '{request.AttendanceAdjustmentRequestId}' was not found."));
        }

        if (!teamResult.Value.Includes(adjustment.EmployeeId))
            return Result.Failure(Error.Forbidden("Mss.NotYourTeam", "This request does not belong to a member of your team."));

        var command = new ApproveAttendanceAdjustmentCommand(request.AttendanceAdjustmentRequestId, teamResult.Value.Manager.Id, request.Comments);

        return await new ApproveAttendanceAdjustmentCommandHandler(unitOfWork, dbContext, dateTimeProvider).Handle(command, cancellationToken);
    }
}
