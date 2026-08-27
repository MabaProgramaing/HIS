using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;

namespace GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.UpdateWarehouseLocation;

public sealed class UpdateWarehouseLocationCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateWarehouseLocationCommand, Result>
{
    public async Task<Result> Handle(UpdateWarehouseLocationCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<WarehouseLocation>();

        var location = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (location is null)
            return Result.Failure(Error.NotFound("WarehouseLocation.NotFound", $"Warehouse location '{request.Id}' was not found."));

        location.Update(
            request.Name, request.ArabicName, request.LocationType, request.Level, request.Capacity,
            request.AllowedCategoryId, request.MinTemperatureCelsius, request.MaxTemperatureCelsius, request.SecurityClass);

        repository.Update(location);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
