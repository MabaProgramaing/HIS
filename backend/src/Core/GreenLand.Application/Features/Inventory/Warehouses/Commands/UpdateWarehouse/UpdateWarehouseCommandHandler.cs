using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Warehouses.Commands.UpdateWarehouse;

public sealed class UpdateWarehouseCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateWarehouseCommand, Result>
{
    public async Task<Result> Handle(UpdateWarehouseCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Warehouse>();

        var warehouse = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (warehouse is null)
            return Result.Failure(Error.NotFound("Warehouse.NotFound", $"Warehouse '{request.Id}' was not found."));

        warehouse.Update(
            request.Name,
            request.Type,
            request.ArabicName,
            request.AddressLine1,
            request.AddressLine2,
            request.City,
            request.Region,
            request.ManagerName,
            request.ManagerContact,
            request.CapacityNotes,
            request.IsDepartmentDestination,
            request.FacilityId);

        repository.Update(warehouse);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
