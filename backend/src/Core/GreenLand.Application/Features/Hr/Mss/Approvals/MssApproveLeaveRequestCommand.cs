using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveRequests.Commands.ApproveLeaveRequest;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Mss.Approvals;

public sealed record MssApproveLeaveRequestCommand(Guid LeaveRequestId, string? Comments) : ICommand, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssApproveLeaveRequestCommandHandler(
    ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider,
    INotificationService notificationService)
    : IRequestHandler<MssApproveLeaveRequestCommand, Result>
{
    public async Task<Result> Handle(MssApproveLeaveRequestCommand request, CancellationToken cancellationToken)
    {
        var teamResult = await employeeResolver.ResolveManagerTeamAsync(cancellationToken);

        if (teamResult.IsFailure)
            return Result.Failure(teamResult.FirstError);

        var leaveRequest = await unitOfWork.Repository<LeaveRequest>().GetByIdAsync(request.LeaveRequestId, cancellationToken);

        if (leaveRequest is null)
            return Result.Failure(Error.NotFound("LeaveRequest.NotFound", $"Leave request '{request.LeaveRequestId}' was not found."));

        if (!teamResult.Value.Includes(leaveRequest.EmployeeId))
            return Result.Failure(Error.Forbidden("Mss.NotYourTeam", "This leave request does not belong to a member of your team."));

        var command = new ApproveLeaveRequestCommand(request.LeaveRequestId, teamResult.Value.Manager.Id, request.Comments);

        return await new ApproveLeaveRequestCommandHandler(unitOfWork, dbContext, dateTimeProvider, notificationService).Handle(command, cancellationToken);
    }
}
