using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Positions.Commands.AbolishPosition;

public sealed class AbolishPositionCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<AbolishPositionCommand, Result>
{
    public async Task<Result> Handle(AbolishPositionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Position>();

        var position = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (position is null)
            return Result.Failure(Error.NotFound("Position.NotFound", $"Position '{request.Id}' was not found."));

        if (position.Status is PositionStatus.Filled)
            return Result.Failure(Error.Conflict("Position.CannotAbolish", "Cannot abolish a filled position -- vacate it first."));

        position.Abolish();

        repository.Update(position);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
