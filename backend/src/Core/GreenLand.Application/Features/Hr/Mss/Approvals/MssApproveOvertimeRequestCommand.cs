using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Overtime.Commands.ApproveOvertimeRequest;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Mss.Approvals;

public sealed record MssApproveOvertimeRequestCommand(Guid Id, string? Comments) : ICommand, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssApproveOvertimeRequestCommandHandler(ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<MssApproveOvertimeRequestCommand, Result>
{
    public async Task<Result> Handle(MssApproveOvertimeRequestCommand request, CancellationToken cancellationToken)
    {
        var teamResult = await employeeResolver.ResolveManagerTeamAsync(cancellationToken);

        if (teamResult.IsFailure)
            return Result.Failure(teamResult.FirstError);

        var overtimeRequest = await unitOfWork.Repository<OvertimeRequest>().GetByIdAsync(request.Id, cancellationToken);

        if (overtimeRequest is null)
            return Result.Failure(Error.NotFound("OvertimeRequest.NotFound", $"Overtime request '{request.Id}' was not found."));

        if (!teamResult.Value.Includes(overtimeRequest.EmployeeId))
            return Result.Failure(Error.Forbidden("Mss.NotYourTeam", "This overtime request does not belong to a member of your team."));

        var command = new ApproveOvertimeRequestCommand(request.Id, teamResult.Value.Manager.Id, request.Comments);

        return await new ApproveOvertimeRequestCommandHandler(unitOfWork, dateTimeProvider).Handle(command, cancellationToken);
    }
}
