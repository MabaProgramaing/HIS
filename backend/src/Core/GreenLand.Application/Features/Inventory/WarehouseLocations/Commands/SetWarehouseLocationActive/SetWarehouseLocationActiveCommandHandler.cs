using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.SetWarehouseLocationActive;

public sealed class SetWarehouseLocationActiveCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetWarehouseLocationActiveCommand, Result>
{
    public async Task<Result> Handle(SetWarehouseLocationActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<WarehouseLocation>();

        var location = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (location is null)
            return Result.Failure(Error.NotFound("WarehouseLocation.NotFound", $"Warehouse location '{request.Id}' was not found."));

        if (request.IsActive)
        {
            location.Activate();
        }
        else
        {
            // Spec §8.3: a location cannot be deactivated while stock still sits in it.
            var hasStock = await dbContext.InventoryTransactions.AsNoTracking()
                .Where(t => t.LocationId == request.Id)
                .Select(t => new { t.Type, t.Quantity })
                .ToListAsync(cancellationToken);

            var onHand = hasStock.Sum(t => InventoryTransaction.IsInbound(t.Type) ? t.Quantity : -t.Quantity);
            if (onHand > 0)
                return Result.Failure(Error.Conflict(
                    "WarehouseLocation.NotEmpty",
                    $"This location still holds {onHand} unit(s) of stock. Move the stock out before deactivating it."));

            location.Deactivate();
        }

        repository.Update(location);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
