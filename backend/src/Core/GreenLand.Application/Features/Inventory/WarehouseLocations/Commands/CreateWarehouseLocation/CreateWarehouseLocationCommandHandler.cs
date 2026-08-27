using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.CreateWarehouseLocation;

public sealed class CreateWarehouseLocationCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateWarehouseLocationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateWarehouseLocationCommand request, CancellationToken cancellationToken)
    {
        var warehouseExists = await dbContext.Warehouses.AsNoTracking()
            .AnyAsync(w => w.Id == request.WarehouseId, cancellationToken);

        if (!warehouseExists)
            return Result.Failure<Guid>(Error.Validation("WarehouseLocation.InvalidWarehouse", "The specified warehouse does not exist."));

        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.WarehouseLocations.AsNoTracking()
            .AnyAsync(l => l.WarehouseId == request.WarehouseId && l.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("WarehouseLocation.CodeTaken", $"Location code '{code}' is already in use in this warehouse."));

        if (request.ParentLocationId is { } parentId)
        {
            var parentInWarehouse = await dbContext.WarehouseLocations.AsNoTracking()
                .AnyAsync(l => l.Id == parentId && l.WarehouseId == request.WarehouseId, cancellationToken);

            if (!parentInWarehouse)
                return Result.Failure<Guid>(Error.Validation(
                    "WarehouseLocation.InvalidParent", "The parent location must belong to the same warehouse."));
        }

        var location = WarehouseLocation.Create(
            request.WarehouseId, request.Code, request.Name, request.ArabicName,
            request.ParentLocationId, request.LocationType, request.Level, request.Capacity,
            request.AllowedCategoryId, request.MinTemperatureCelsius, request.MaxTemperatureCelsius, request.SecurityClass);

        await unitOfWork.Repository<WarehouseLocation>().AddAsync(location, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(location.Id);
    }
}
