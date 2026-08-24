using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ShiftMarketplace.Commands.CancelShiftSwapRequest;

public sealed class CancelShiftSwapRequestCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<CancelShiftSwapRequestCommand, Result>
{
    public async Task<Result> Handle(CancelShiftSwapRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ShiftSwapRequest>();
        var swapRequest = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (swapRequest is null)
            return Result.Failure(Error.NotFound("ShiftSwapRequest.NotFound", $"Shift swap request '{request.Id}' was not found."));

        if (swapRequest.Status != ShiftSwapStatus.Pending)
            return Result.Failure(Error.Conflict("ShiftSwapRequest.NotPending", "Only a pending request can be cancelled."));

        swapRequest.Cancel();
        repository.Update(swapRequest);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
