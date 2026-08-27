using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Overtime.Commands.RejectOvertimeRequest;

public sealed class RejectOvertimeRequestCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RejectOvertimeRequestCommand, Result>
{
    public async Task<Result> Handle(RejectOvertimeRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OvertimeRequest>();
        var overtimeRequest = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (overtimeRequest is null)
            return Result.Failure(Error.NotFound("OvertimeRequest.NotFound", $"Overtime request '{request.Id}' was not found."));

        if (overtimeRequest.Status != OvertimeStatus.Pending)
            return Result.Failure(Error.Conflict("OvertimeRequest.NotPending", "Only a pending overtime request can be rejected."));

        var approverExists = await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverId, cancellationToken) is not null;

        if (!approverExists)
            return Result.Failure(Error.Validation("OvertimeRequest.InvalidApprover", "The specified approver does not exist."));

        if (request.ApproverId == overtimeRequest.EmployeeId)
            return Result.Failure(Error.Forbidden("OvertimeRequest.CannotApproveOwnRequest", "You cannot reject your own overtime request."));

        overtimeRequest.Reject(request.ApproverId, request.Comments, dateTimeProvider.UtcNow);

        repository.Update(overtimeRequest);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
