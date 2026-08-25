using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Warehouses.Commands.UpdateWarehouseManager;

public sealed class UpdateWarehouseManagerCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateWarehouseManagerCommand, Result>
{
    public async Task<Result> Handle(UpdateWarehouseManagerCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Warehouse>();

        var warehouse = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (warehouse is null)
            return Result.Failure(Error.NotFound("Warehouse.NotFound", $"Warehouse '{request.Id}' was not found."));

        warehouse.UpdateManagerContact(request.ManagerName, request.ManagerContact);

        repository.Update(warehouse);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
