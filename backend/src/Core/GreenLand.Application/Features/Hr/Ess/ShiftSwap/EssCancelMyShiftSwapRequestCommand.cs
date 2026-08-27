using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ShiftMarketplace.Commands.CancelShiftSwapRequest;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.ShiftSwap;

public sealed record EssCancelMyShiftSwapRequestCommand(Guid Id) : ICommand, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssCancelMyShiftSwapRequestCommandHandler(ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork)
    : IRequestHandler<EssCancelMyShiftSwapRequestCommand, Result>
{
    public async Task<Result> Handle(EssCancelMyShiftSwapRequestCommand request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure(employeeResult.FirstError);

        var swapRequest = await unitOfWork.Repository<ShiftSwapRequest>().GetByIdAsync(request.Id, cancellationToken);

        if (swapRequest is null)
            return Result.Failure(Error.NotFound("ShiftSwapRequest.NotFound", $"Shift swap request '{request.Id}' was not found."));

        if (swapRequest.RequesterEmployeeId != employeeResult.Value.Id)
            return Result.Failure(Error.Forbidden("Ess.NotYourRequest", "You can only cancel your own shift swap requests."));

        return await new CancelShiftSwapRequestCommandHandler(unitOfWork).Handle(new CancelShiftSwapRequestCommand(request.Id), cancellationToken);
    }
}
