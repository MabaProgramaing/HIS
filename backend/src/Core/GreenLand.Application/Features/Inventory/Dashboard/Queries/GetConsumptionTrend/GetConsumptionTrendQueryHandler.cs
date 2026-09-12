using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Dashboard.DTOs;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Dashboard.Queries.GetConsumptionTrend;

/// <summary>
/// Aggregate monthly issued-quantity trend across items (optionally scoped to one item/warehouse),
/// feeding the Phase 21 consumption trend chart. Generalizes the per-item monthly bucketing that
/// GetItemMovementAnalysisQueryHandler already does for a single item into an aggregate view.
/// </summary>
public sealed class GetConsumptionTrendQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetConsumptionTrendQuery, Result<ConsumptionTrendReportDto>>
{
    public async Task<Result<ConsumptionTrendReportDto>> Handle(
        GetConsumptionTrendQuery request, CancellationToken cancellationToken)
    {
        var monthsBack = request.MonthsBack is < 1 or > 36 ? 12 : request.MonthsBack;

        var now = DateTimeOffset.UtcNow;
        var periodStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero).AddMonths(-(monthsBack - 1));

        var query = dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.Type == InventoryTransactionType.Issue)
            // A facility-bound reader sees their own site's consumption, whatever warehouse filter they add.
            .InFacility(dbContext, request.FacilityId, t => t.WarehouseId);

        if (request.ItemId is not null)
            query = query.Where(t => t.ItemId == request.ItemId);

        if (request.WarehouseId is not null)
            query = query.Where(t => t.WarehouseId == request.WarehouseId);

        // Grouped by month in the database. This used to read every Issue transaction ever recorded
        // into memory before looking at the date, because SQLite -- which only the test fixture uses
        // -- cannot translate a DateTimeOffset comparison. What comes back now is one row per month
        // rather than one per transaction; the tests run on Postgres for that reason.
        var totalsByMonth = await query
            .Where(t => t.CreatedAt >= periodStart)
            .GroupBy(t => new { t.CreatedAt.Year, t.CreatedAt.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, TotalIssued = g.Sum(t => t.Quantity) })
            .ToDictionaryAsync(g => (g.Year, g.Month), g => g.TotalIssued, cancellationToken);

        // Every month in the window appears, including the ones with nothing in them: a trend line
        // with gaps in it is not a trend line.
        var monthlyTrend = Enumerable.Range(0, monthsBack)
            .Select(offset => periodStart.AddMonths(offset))
            .Select(monthStart => new MonthlyConsumptionDto(
                monthStart.Year,
                monthStart.Month,
                totalsByMonth.GetValueOrDefault((monthStart.Year, monthStart.Month), 0m)))
            .ToList();

        return Result.Success(new ConsumptionTrendReportDto(monthsBack, request.ItemId, request.WarehouseId, monthlyTrend));
    }
}
