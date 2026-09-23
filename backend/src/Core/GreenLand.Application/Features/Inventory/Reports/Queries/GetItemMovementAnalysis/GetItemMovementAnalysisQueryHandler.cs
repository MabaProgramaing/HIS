using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Reports.DTOs;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Reports.Queries.GetItemMovementAnalysis;

/// <summary>
/// Derives per-item demand analytics purely from the existing InventoryTransaction ledger --
/// no new tables or stored aggregates. This domain has Receipt/Issue/Adjustment transaction
/// types (a hospital supply chain, not retail), so "demand" here means Issue quantity (stock
/// leaving to wards/departments), not sales.
///
/// Three grouped queries answer everything: one row per warehouse (on hand over the whole
/// history, received and issued in the period), one row per calendar month back to the start of
/// the comparison period, and the balance carried into the period. The item's entire ledger used
/// to be loaded and folded here; a fast-moving item has years of rows.
/// </summary>
public sealed class GetItemMovementAnalysisQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetItemMovementAnalysisQuery, Result<ItemMovementAnalysisDto>>
{
    private sealed record MonthTotals(int Year, int Month, decimal Received, decimal Issued, decimal Adjusted);

    public async Task<Result<ItemMovementAnalysisDto>> Handle(
        GetItemMovementAnalysisQuery request, CancellationToken cancellationToken)
    {
        var item = await dbContext.Items.AsNoTracking()
            .Where(i => i.Id == request.ItemId)
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .FirstOrDefaultAsync(cancellationToken);

        if (item is null)
            return Result.Failure<ItemMovementAnalysisDto>(Error.NotFound("Item.NotFound", $"Item '{request.ItemId}' was not found."));

        var monthsBack = request.MonthsBack is < 1 or > 36 ? 12 : request.MonthsBack;
        var now = DateTimeOffset.UtcNow;
        var periodStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero).AddMonths(-(monthsBack - 1));
        var previousPeriodStart = periodStart.AddMonths(-monthsBack);

        var ledger = dbContext.InventoryTransactions.AsNoTracking().Where(t => t.ItemId == request.ItemId);

        // Per warehouse: the balance is the whole history, the period figures only the window --
        // both conditional sums over the same grouped rows.
        var warehouseTotals = await ledger
            .GroupBy(t => t.WarehouseId)
            .Select(g => new
            {
                WarehouseId = g.Key,
                QuantityOnHand = g.Sum(t => InventoryTransaction.InboundTypes.Contains(t.Type) ? t.Quantity : -t.Quantity),
                PeriodReceived = g.Sum(t => t.CreatedAt >= periodStart && InventoryTransaction.InboundTypes.Contains(t.Type) ? t.Quantity : 0m),
                PeriodIssued = g.Sum(t => t.CreatedAt >= periodStart && t.Type == InventoryTransactionType.Issue ? t.Quantity : 0m),
            })
            .ToListAsync(cancellationToken);

        var currentStockOnHand = warehouseTotals.Sum(w => w.QuantityOnHand);

        // Per calendar month, back to the start of the comparison period so the trend has its
        // previous period without a second query.
        var monthTotals = await ledger
            .Where(t => t.CreatedAt >= previousPeriodStart)
            .GroupBy(t => new { t.CreatedAt.Year, t.CreatedAt.Month })
            .Select(g => new MonthTotals(
                g.Key.Year,
                g.Key.Month,
                g.Sum(t => t.Type == InventoryTransactionType.Receipt || t.Type == InventoryTransactionType.OpeningBalance ? t.Quantity : 0m),
                g.Sum(t => t.Type == InventoryTransactionType.Issue ? t.Quantity : 0m),
                g.Sum(t => t.Type == InventoryTransactionType.PositiveAdjustment ? t.Quantity
                    : t.Type == InventoryTransactionType.NegativeAdjustment ? -t.Quantity : 0m)))
            .ToListAsync(cancellationToken);

        var balanceBeforePeriod = await ledger
            .Where(t => t.CreatedAt < periodStart)
            .SumAsync(t => InventoryTransaction.InboundTypes.Contains(t.Type) ? t.Quantity : -t.Quantity, cancellationToken);

        var monthlyBreakdown = BuildMonthlyBreakdown(monthTotals, balanceBeforePeriod, periodStart, monthsBack);

        var totalIssuedInPeriod = monthlyBreakdown.Sum(m => m.IssuedQuantity);
        var totalReceivedInPeriod = monthlyBreakdown.Sum(m => m.ReceivedQuantity);

        var periodDays = Math.Max(1, (now - periodStart).Days);
        var averageDailyIssueQuantity = totalIssuedInPeriod / periodDays;

        decimal? daysOfStockRemaining = averageDailyIssueQuantity > 0
            ? Math.Max(0, currentStockOnHand) / averageDailyIssueQuantity
            : null;

        // Turnover rate = quantity issued in the period / average stock held during the period.
        // Average stock is approximated from the monthly end-of-month balances (a common,
        // cheap proxy when no daily snapshot table exists).
        var averageMonthlyBalance = monthlyBreakdown.Count > 0
            ? monthlyBreakdown.Average(m => m.EndOfMonthBalance)
            : 0m;

        var turnoverRate = averageMonthlyBalance > 0 ? totalIssuedInPeriod / averageMonthlyBalance : 0m;

        var previousPeriodIssued = monthTotals
            .Where(m => new DateTimeOffset(m.Year, m.Month, 1, 0, 0, 0, TimeSpan.Zero) < periodStart)
            .Sum(m => m.Issued);

        var trendPercent = previousPeriodIssued > 0
            ? (totalIssuedInPeriod - previousPeriodIssued) / previousPeriodIssued * 100m
            : (totalIssuedInPeriod > 0 ? 100m : 0m);

        var peakMonth = monthlyBreakdown.OrderByDescending(m => m.IssuedQuantity).FirstOrDefault();

        var warehouseIds = warehouseTotals.Select(t => t.WarehouseId).ToList();

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.Code, w.Name, w.ArabicName })
            .ToDictionaryAsync(w => w.Id, cancellationToken);

        var warehouseBreakdown = warehouseTotals
            .Where(t => warehouses.ContainsKey(t.WarehouseId))
            .Select(t =>
            {
                var warehouse = warehouses[t.WarehouseId];

                return new WarehouseMovementBreakdownDto(
                    warehouse.Id, warehouse.Code, warehouse.Name, warehouse.ArabicName,
                    t.QuantityOnHand, t.PeriodReceived, t.PeriodIssued);
            })
            .OrderByDescending(w => w.QuantityOnHand)
            .ToList();

        var dto = new ItemMovementAnalysisDto(
            item.Id,
            item.Code,
            item.Name,
            item.ArabicName,
            monthsBack,
            currentStockOnHand,
            averageDailyIssueQuantity,
            daysOfStockRemaining,
            turnoverRate,
            totalIssuedInPeriod,
            totalReceivedInPeriod,
            trendPercent,
            peakMonth?.IssuedQuantity > 0 ? peakMonth.Month : null,
            peakMonth?.IssuedQuantity > 0 ? peakMonth.Year : null,
            peakMonth?.IssuedQuantity ?? 0,
            monthlyBreakdown,
            warehouseBreakdown);

        return Result.Success(dto);
    }

    /// <summary>Every month of the window, in order, with a running balance -- a month with no movement still appears.</summary>
    private static List<MonthlyMovementDto> BuildMonthlyBreakdown(
        IReadOnlyList<MonthTotals> monthTotals, decimal balanceBeforePeriod, DateTimeOffset periodStart, int monthsBack)
    {
        var byMonth = monthTotals.ToDictionary(m => (m.Year, m.Month));
        var runningBalance = balanceBeforePeriod;
        var result = new List<MonthlyMovementDto>();

        foreach (var offset in Enumerable.Range(0, monthsBack))
        {
            var monthStart = periodStart.AddMonths(offset);
            var totals = byMonth.GetValueOrDefault((monthStart.Year, monthStart.Month));

            var received = totals?.Received ?? 0m;
            var issued = totals?.Issued ?? 0m;
            var adjusted = totals?.Adjusted ?? 0m;

            runningBalance += received - issued + adjusted;

            result.Add(new MonthlyMovementDto(monthStart.Year, monthStart.Month, received, issued, adjusted, runningBalance));
        }

        return result;
    }
}
