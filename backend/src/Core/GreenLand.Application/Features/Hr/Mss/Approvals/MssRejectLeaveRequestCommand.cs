using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveRequests.Commands.RejectLeaveRequest;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Mss.Approvals;

public sealed record MssRejectLeaveRequestCommand(Guid LeaveRequestId, string Reason) : ICommand, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssRejectLeaveRequestCommandHandler(
    ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider,
    INotificationService notificationService)
    : IRequestHandler<MssRejectLeaveRequestCommand, Result>
{
    public async Task<Result> Handle(MssRejectLeaveRequestCommand request, CancellationToken cancellationToken)
    {
        var teamResult = await employeeResolver.ResolveManagerTeamAsync(cancellationToken);

        if (teamResult.IsFailure)
            return Result.Failure(teamResult.FirstError);

        var leaveRequest = await unitOfWork.Repository<LeaveRequest>().GetByIdAsync(request.LeaveRequestId, cancellationToken);

        if (leaveRequest is null)
            return Result.Failure(Error.NotFound("LeaveRequest.NotFound", $"Leave request '{request.LeaveRequestId}' was not found."));

        if (!teamResult.Value.Includes(leaveRequest.EmployeeId))
            return Result.Failure(Error.Forbidden("Mss.NotYourTeam", "This leave request does not belong to a member of your team."));

        var command = new RejectLeaveRequestCommand(request.LeaveRequestId, teamResult.Value.Manager.Id, request.Reason);

        return await new RejectLeaveRequestCommandHandler(unitOfWork, dbContext, dateTimeProvider, notificationService).Handle(command, cancellationToken);
    }
}
