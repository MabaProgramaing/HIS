using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Positions.Commands.SetPositionActive;

public sealed class SetPositionActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetPositionActiveCommand, Result>
{
    public async Task<Result> Handle(SetPositionActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Position>();

        var position = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (position is null)
            return Result.Failure(Error.NotFound("Position.NotFound", $"Position '{request.Id}' was not found."));

        if (request.IsActive)
            position.Activate();
        else
            position.Deactivate();

        repository.Update(position);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
