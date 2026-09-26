using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Replenishment.Queries.GetStockCover;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Dashboard.Queries.GetCoverHeatmap;

// ---- Days-of-cover heatmap, warehouse × category (HIS-061) --------------------------------------
//
// The HIS-052 reader gives cover per item and warehouse; the dashboard wants one cell per warehouse
// and item category. A cell is the group's on-hand over the group's daily consumption -- the days
// the shelf lasts for that category at that site -- so a category with many slow items and one fast
// one reads as what it is, not as an average of unrelated numbers. No consumption in the window
// means the cell is unknown, not infinite.

public sealed record CoverHeatmapAxisDto(Guid Id, string Code, string Name, string? ArabicName);

/// <param name="CoverDays">Null when nothing in the cell was consumed in the window.</param>
/// <param name="ItemCount">Items in the cell that hold stock or were consumed.</param>
public sealed record CoverHeatmapCellDto(Guid WarehouseId, Guid CategoryId, decimal? CoverDays, decimal OnHand, decimal AverageDailyConsumption, int ItemCount, StockCoverStatus Status);

public sealed record CoverHeatmapDto(
    IReadOnlyList<CoverHeatmapAxisDto> Warehouses,
    IReadOnlyList<CoverHeatmapAxisDto> Categories,
    IReadOnlyList<CoverHeatmapCellDto> Cells,
    int WindowDays);

public sealed record GetCoverHeatmapQuery(int WindowDays = StockCoverReader.DefaultWindowDays)
    : IQuery<Result<CoverHeatmapDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:dashboard:read";

    public Guid? FacilityId { get; set; }
}

public sealed class GetCoverHeatmapQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetCoverHeatmapQuery, Result<CoverHeatmapDto>>
{
    public async Task<Result<CoverHeatmapDto>> Handle(GetCoverHeatmapQuery request, CancellationToken cancellationToken)
    {
        if (request.WindowDays is < 1 or > 365)
            return Result.Failure<CoverHeatmapDto>(Error.Validation("CoverHeatmap.WindowDays", "The window must be between 1 and 365 days."));

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => w.IsActive)
            .InFacility(dbContext, request.FacilityId, w => w.Id)
            .OrderBy(w => w.Code)
            .Select(w => new CoverHeatmapAxisDto(w.Id, w.Code, w.Name, w.ArabicName))
            .ToListAsync(cancellationToken);

        if (warehouses.Count == 0)
            return Result.Success(new CoverHeatmapDto([], [], [], request.WindowDays));

        var rows = await StockCoverReader.ReadAsync(
            dbContext, warehouses.Select(w => w.Id).ToList(), null, request.WindowDays, clock.UtcNow, cancellationToken);

        if (rows.Count == 0)
            return Result.Success(new CoverHeatmapDto(warehouses, [], [], request.WindowDays));

        var itemIds = rows.Select(r => r.ItemId).Distinct().ToList();

        var categoryByItem = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.CategoryId })
            .ToDictionaryAsync(i => i.Id, i => i.CategoryId, cancellationToken);

        var cells = rows
            .Where(r => categoryByItem.ContainsKey(r.ItemId))
            .GroupBy(r => new { r.WarehouseId, CategoryId = categoryByItem[r.ItemId] })
            .Select(g => Cell(g.Key.WarehouseId, g.Key.CategoryId, g.ToList()))
            .ToList();

        var categoryIds = cells.Select(c => c.CategoryId).Distinct().ToList();

        var categories = await dbContext.ItemCategories.AsNoTracking()
            .Where(c => categoryIds.Contains(c.Id))
            .OrderBy(c => c.Code)
            .Select(c => new CoverHeatmapAxisDto(c.Id, c.Code, c.Name, c.ArabicName))
            .ToListAsync(cancellationToken);

        return Result.Success(new CoverHeatmapDto(warehouses, categories, cells, request.WindowDays));
    }

    /// <summary>The group's shelf over the group's rate: the days this category lasts at this site.</summary>
    public static CoverHeatmapCellDto Cell(Guid warehouseId, Guid categoryId, IReadOnlyList<StockCoverDto> rows)
    {
        var onHand = rows.Sum(r => r.OnHand);
        var consumption = rows.Sum(r => r.AverageDailyConsumption);
        var coverDays = StockCoverMath.CoverDays(onHand, consumption);
        // The longest lead time in the cell is the one that decides whether the cell is safe.
        var leadTime = rows.Where(r => r.SupplierLeadTimeDays is not null).Select(r => r.SupplierLeadTimeDays!.Value).DefaultIfEmpty().Max();

        return new CoverHeatmapCellDto(
            warehouseId, categoryId, coverDays, onHand, consumption, rows.Count,
            StockCoverMath.Status(coverDays, leadTime == 0 ? null : leadTime));
    }
}
