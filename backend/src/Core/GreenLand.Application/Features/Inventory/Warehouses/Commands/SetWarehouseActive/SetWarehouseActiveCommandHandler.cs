using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Warehouses.Commands.SetWarehouseActive;

public sealed class SetWarehouseActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetWarehouseActiveCommand, Result>
{
    public async Task<Result> Handle(SetWarehouseActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Warehouse>();

        var warehouse = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (warehouse is null)
            return Result.Failure(Error.NotFound("Warehouse.NotFound", $"Warehouse '{request.Id}' was not found."));

        if (request.IsActive)
            warehouse.Activate();
        else
            warehouse.Deactivate();

        repository.Update(warehouse);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
