using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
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
            .Where(t => t.Type == InventoryTransactionType.Issue);

        if (request.ItemId is not null)
            query = query.Where(t => t.ItemId == request.ItemId);

        if (request.WarehouseId is not null)
            query = query.Where(t => t.WarehouseId == request.WarehouseId);

        // Materialize first, then apply the date-range filter in memory -- see
        // GetIssuesListQueryHandler for why DateTimeOffset range comparisons don't translate on
        // the SQLite test provider.
        var issues = await query
            .Select(t => new { t.Quantity, t.CreatedAt })
            .ToListAsync(cancellationToken);

        var periodIssues = issues.Where(t => t.CreatedAt >= periodStart).ToList();

        var months = Enumerable.Range(0, monthsBack)
            .Select(offset => periodStart.AddMonths(offset))
            .ToList();

        var monthlyTrend = months
            .Select(monthStart =>
            {
                var monthEnd = monthStart.AddMonths(1);
                var totalIssued = periodIssues
                    .Where(t => t.CreatedAt >= monthStart && t.CreatedAt < monthEnd)
                    .Sum(t => t.Quantity);

                return new MonthlyConsumptionDto(monthStart.Year, monthStart.Month, totalIssued);
            })
            .ToList();

        return Result.Success(new ConsumptionTrendReportDto(monthsBack, request.ItemId, request.WarehouseId, monthlyTrend));
    }
}
