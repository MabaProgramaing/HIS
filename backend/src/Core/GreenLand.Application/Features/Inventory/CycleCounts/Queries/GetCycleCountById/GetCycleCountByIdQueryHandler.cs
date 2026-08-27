using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.CycleCounts.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Queries.GetCycleCountById;

public sealed class GetCycleCountByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetCycleCountByIdQuery, Result<CycleCountDto>>
{
    public async Task<Result<CycleCountDto>> Handle(GetCycleCountByIdQuery request, CancellationToken cancellationToken)
    {
        var cycleCount = await dbContext.CycleCounts
            .AsNoTracking()
            .Where(c => c.Id == request.Id)
            .Select(c => new
            {
                c.Id,
                c.Number,
                c.WarehouseId,
                c.ScheduledDate,
                c.Status,
                c.Notes,
                c.CreatedAt,
                Lines = c.Lines.Select(l => new { l.Id, l.ItemId, l.ExpectedQuantity, l.CountedQuantity }).ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (cycleCount is null)
            return Result.Failure<CycleCountDto>(Error.NotFound("CycleCount.NotFound", $"Cycle count '{request.Id}' was not found."));

        var warehouse = await dbContext.Warehouses.AsNoTracking()
            .Where(w => w.Id == cycleCount.WarehouseId)
            .Select(w => new { w.Name, w.ArabicName })
            .FirstAsync(cancellationToken);

        var itemIds = cycleCount.Lines.Select(l => l.ItemId).ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var lineDtos = cycleCount.Lines
            .Select(l => new CycleCountLineDto(
                l.Id,
                l.ItemId,
                items[l.ItemId].Code,
                items[l.ItemId].Name,
                items[l.ItemId].ArabicName,
                l.ExpectedQuantity,
                l.CountedQuantity,
                l.CountedQuantity.HasValue ? l.CountedQuantity.Value - l.ExpectedQuantity : null))
            .ToList();

        var dto = new CycleCountDto(
            cycleCount.Id,
            cycleCount.Number,
            cycleCount.WarehouseId,
            warehouse.Name,
            warehouse.ArabicName,
            cycleCount.ScheduledDate,
            cycleCount.Status,
            cycleCount.Notes,
            cycleCount.CreatedAt,
            lineDtos);

        return Result.Success(dto);
    }
}
