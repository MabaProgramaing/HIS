using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ShiftMarketplace.Commands.RejectShiftSwapRequest;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Mss.Approvals;

public sealed record MssRejectShiftSwapRequestCommand(Guid Id, string? Comments) : ICommand, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssRejectShiftSwapRequestCommandHandler(ICurrentEmployeeResolver employeeResolver, IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<MssRejectShiftSwapRequestCommand, Result>
{
    public async Task<Result> Handle(MssRejectShiftSwapRequestCommand request, CancellationToken cancellationToken)
    {
        var teamResult = await employeeResolver.ResolveManagerTeamAsync(cancellationToken);

        if (teamResult.IsFailure)
            return Result.Failure(teamResult.FirstError);

        var swapRequest = await unitOfWork.Repository<ShiftSwapRequest>().GetByIdAsync(request.Id, cancellationToken);

        if (swapRequest is null)
            return Result.Failure(Error.NotFound("ShiftSwapRequest.NotFound", $"Shift swap request '{request.Id}' was not found."));

        if (!teamResult.Value.Includes(swapRequest.RequesterEmployeeId))
            return Result.Failure(Error.Forbidden("Mss.NotYourTeam", "This shift swap request does not belong to a member of your team."));

        var command = new RejectShiftSwapRequestCommand(request.Id, teamResult.Value.Manager.Id, request.Comments);

        return await new RejectShiftSwapRequestCommandHandler(unitOfWork, dateTimeProvider).Handle(command, cancellationToken);
    }
}
