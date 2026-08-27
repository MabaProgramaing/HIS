using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Warehouses.Commands.CreateWarehouse;

public sealed class CreateWarehouseCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateWarehouseCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateWarehouseCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var exists = await dbContext.Warehouses.AsNoTracking().AnyAsync(w => w.Code == code, cancellationToken);

        if (exists)
            return Result.Failure<Guid>(Error.Conflict("Warehouse.CodeTaken", $"Warehouse code '{code}' is already in use."));

        var warehouse = Warehouse.Create(
            request.Code,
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

        await unitOfWork.Repository<Warehouse>().AddAsync(warehouse, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(warehouse.Id);
    }
}
