using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveRequests.Commands.CancelLeaveRequest;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Leave;

public sealed record EssCancelMyLeaveRequestCommand(Guid Id, string? Reason) : ICommand, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssCancelMyLeaveRequestCommandHandler(ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<EssCancelMyLeaveRequestCommand, Result>
{
    public async Task<Result> Handle(EssCancelMyLeaveRequestCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure(employeeResult.FirstError);

        var leaveRequest = await unitOfWork.Repository<LeaveRequest>().GetByIdAsync(request.Id, cancellationToken);

        if (leaveRequest is null)
            return Result.Failure(Error.NotFound("LeaveRequest.NotFound", $"Leave request '{request.Id}' was not found."));

        if (leaveRequest.EmployeeId != employeeResult.Value.Id)
            return Result.Failure(Error.Forbidden("Ess.NotYourRequest", "You can only cancel your own leave requests."));

        var command = new CancelLeaveRequestCommand(request.Id, request.Reason);

        return await new CancelLeaveRequestCommandHandler(unitOfWork, dateTimeProvider).Handle(command, cancellationToken);
    }
}
