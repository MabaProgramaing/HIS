using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Positions.Commands.UnfreezePosition;

public sealed class UnfreezePositionCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UnfreezePositionCommand, Result>
{
    public async Task<Result> Handle(UnfreezePositionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Position>();

        var position = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (position is null)
            return Result.Failure(Error.NotFound("Position.NotFound", $"Position '{request.Id}' was not found."));

        if (position.Status is not PositionStatus.Frozen)
            return Result.Failure(Error.Conflict("Position.CannotUnfreeze", "Only a frozen position can be unfrozen."));

        position.Unfreeze();

        repository.Update(position);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
