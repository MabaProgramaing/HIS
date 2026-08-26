using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ShiftMarketplace.Commands.RejectShiftSwapRequest;

public sealed class RejectShiftSwapRequestCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RejectShiftSwapRequestCommand, Result>
{
    public async Task<Result> Handle(RejectShiftSwapRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ShiftSwapRequest>();
        var swapRequest = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (swapRequest is null)
            return Result.Failure(Error.NotFound("ShiftSwapRequest.NotFound", $"Shift swap request '{request.Id}' was not found."));

        if (swapRequest.Status != ShiftSwapStatus.Pending)
            return Result.Failure(Error.Conflict("ShiftSwapRequest.NotPending", "Only a pending request can be rejected."));

        var approverExists = await unitOfWork.Repository<Employee>().GetByIdAsync(request.DecidedByEmployeeId, cancellationToken) is not null;

        if (!approverExists)
            return Result.Failure(Error.Validation("ShiftSwapRequest.InvalidApprover", "The specified approver does not exist."));

        if (request.DecidedByEmployeeId == swapRequest.RequesterEmployeeId || request.DecidedByEmployeeId == swapRequest.TargetEmployeeId)
            return Result.Failure(Error.Forbidden("ShiftSwapRequest.CannotApproveOwnRequest", "You cannot reject a shift swap request you are a party to."));

        swapRequest.Reject(request.DecidedByEmployeeId, request.Comments, dateTimeProvider.UtcNow);
        repository.Update(swapRequest);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
