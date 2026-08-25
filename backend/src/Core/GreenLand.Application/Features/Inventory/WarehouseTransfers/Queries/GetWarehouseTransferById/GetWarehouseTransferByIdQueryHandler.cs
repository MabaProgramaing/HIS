using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.WarehouseTransfers.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.WarehouseTransfers.Queries.GetWarehouseTransferById;

public sealed class GetWarehouseTransferByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetWarehouseTransferByIdQuery, Result<WarehouseTransferDto>>
{
    public async Task<Result<WarehouseTransferDto>> Handle(GetWarehouseTransferByIdQuery request, CancellationToken cancellationToken)
    {
        var transfer = await dbContext.WarehouseTransfers
            .AsNoTracking()
            .Where(t => t.Id == request.Id)
            .Select(t => new
            {
                t.Id,
                t.Number,
                t.SourceWarehouseId,
                t.DestinationWarehouseId,
                t.Status,
                t.ReferenceNumber,
                t.CreatedAt,
                Lines = t.Lines.Select(l => new { l.Id, l.ItemId, l.Quantity }).ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (transfer is null)
            return Result.Failure<WarehouseTransferDto>(Error.NotFound("WarehouseTransfer.NotFound", $"Warehouse transfer '{request.Id}' was not found."));

        var sourceWarehouseName = await dbContext.Warehouses.AsNoTracking()
            .Where(w => w.Id == transfer.SourceWarehouseId)
            .Select(w => w.Name)
            .FirstAsync(cancellationToken);

        var destinationWarehouseName = await dbContext.Warehouses.AsNoTracking()
            .Where(w => w.Id == transfer.DestinationWarehouseId)
            .Select(w => w.Name)
            .FirstAsync(cancellationToken);

        var itemIds = transfer.Lines.Select(l => l.ItemId).ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var lineDtos = transfer.Lines
            .Select(l => new WarehouseTransferLineDto(l.Id, l.ItemId, items[l.ItemId].Code, items[l.ItemId].Name, l.Quantity))
            .ToList();

        var dto = new WarehouseTransferDto(
            transfer.Id,
            transfer.Number,
            transfer.SourceWarehouseId,
            sourceWarehouseName,
            transfer.DestinationWarehouseId,
            destinationWarehouseName,
            transfer.Status,
            transfer.ReferenceNumber,
            transfer.CreatedAt,
            lineDtos);

        return Result.Success(dto);
    }
}
