using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;

namespace GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.SetWarehouseLocationActive;

public sealed class SetWarehouseLocationActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetWarehouseLocationActiveCommand, Result>
{
    public async Task<Result> Handle(SetWarehouseLocationActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<WarehouseLocation>();

        var location = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (location is null)
            return Result.Failure(Error.NotFound("WarehouseLocation.NotFound", $"Warehouse location '{request.Id}' was not found."));

        if (request.IsActive)
            location.Activate();
        else
            location.Deactivate();

        repository.Update(location);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
