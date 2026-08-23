using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Positions.Commands.FreezePosition;

public sealed class FreezePositionCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<FreezePositionCommand, Result>
{
    public async Task<Result> Handle(FreezePositionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Position>();

        var position = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (position is null)
            return Result.Failure(Error.NotFound("Position.NotFound", $"Position '{request.Id}' was not found."));

        if (position.Status is not PositionStatus.Vacant)
            return Result.Failure(Error.Conflict("Position.CannotFreeze", "Only a vacant position can be frozen."));

        position.Freeze();

        repository.Update(position);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
