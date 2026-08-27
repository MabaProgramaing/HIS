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
/// </summary>
public sealed class GetItemMovementAnalysisQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetItemMovementAnalysisQuery, Result<ItemMovementAnalysisDto>>
{
    private sealed record RawTransaction(Guid WarehouseId, InventoryTransactionType Type, decimal Quantity, DateTimeOffset CreatedAt);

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

        // Pull every transaction for this item, not just the period window, so the "current
        // balance" and "end-of-month balance" figures below are computed from the item's whole
        // history, matching how GetStockBalanceQueryHandler derives balance -- never storing it.
        var allTransactions = await dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.ItemId == request.ItemId)
            .Select(t => new RawTransaction(t.WarehouseId, t.Type, t.Quantity, t.CreatedAt))
            .ToListAsync(cancellationToken);

        var currentStockOnHand = allTransactions.Sum(t => InventoryTransaction.IsInbound(t.Type) ? t.Quantity : -t.Quantity);

        var warehouseIds = allTransactions.Select(t => t.WarehouseId).Distinct().ToList();

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.Code, w.Name, w.ArabicName })
            .ToDictionaryAsync(w => w.Id, cancellationToken);

        var periodTransactions = allTransactions.Where(t => t.CreatedAt >= periodStart).ToList();

        var monthlyBreakdown = BuildMonthlyBreakdown(allTransactions, periodStart, monthsBack);

        var totalIssuedInPeriod = periodTransactions.Where(t => t.Type == InventoryTransactionType.Issue).Sum(t => t.Quantity);
        var totalReceivedInPeriod = periodTransactions
            .Where(t => t.Type is InventoryTransactionType.Receipt or InventoryTransactionType.OpeningBalance)
            .Sum(t => t.Quantity);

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

        var previousPeriodStart = periodStart.AddMonths(-monthsBack);
        var previousPeriodIssued = allTransactions
            .Where(t => t.Type == InventoryTransactionType.Issue && t.CreatedAt >= previousPeriodStart && t.CreatedAt < periodStart)
            .Sum(t => t.Quantity);

        var trendPercent = previousPeriodIssued > 0
            ? (totalIssuedInPeriod - previousPeriodIssued) / previousPeriodIssued * 100m
            : (totalIssuedInPeriod > 0 ? 100m : 0m);

        var peakMonth = monthlyBreakdown.OrderByDescending(m => m.IssuedQuantity).FirstOrDefault();

        var warehouseBreakdown = allTransactions
            .Where(t => warehouses.ContainsKey(t.WarehouseId))
            .GroupBy(t => t.WarehouseId)
            .Select(g =>
            {
                var warehouse = warehouses[g.Key];
                var quantityOnHand = g.Sum(t => InventoryTransaction.IsInbound(t.Type) ? t.Quantity : -t.Quantity);
                var periodReceived = g.Where(t => t.CreatedAt >= periodStart && InventoryTransaction.IsInbound(t.Type)).Sum(t => t.Quantity);
                var periodIssued = g.Where(t => t.CreatedAt >= periodStart && t.Type == InventoryTransactionType.Issue).Sum(t => t.Quantity);

                return new WarehouseMovementBreakdownDto(
                    warehouse.Id, warehouse.Code, warehouse.Name, warehouse.ArabicName, quantityOnHand, periodReceived, periodIssued);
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

    private static List<MonthlyMovementDto> BuildMonthlyBreakdown(
        IReadOnlyList<RawTransaction> allTransactions, DateTimeOffset periodStart, int monthsBack)
    {
        var months = Enumerable.Range(0, monthsBack)
            .Select(offset => periodStart.AddMonths(offset))
            .ToList();

        var balanceBeforePeriod = allTransactions
            .Where(t => t.CreatedAt < periodStart)
            .Sum(t => InventoryTransaction.IsInbound(t.Type) ? t.Quantity : -t.Quantity);

        var runningBalance = balanceBeforePeriod;
        var result = new List<MonthlyMovementDto>();

        foreach (var monthStart in months)
        {
            var monthEnd = monthStart.AddMonths(1);

            var monthTransactions = allTransactions
                .Where(t => t.CreatedAt >= monthStart && t.CreatedAt < monthEnd)
                .ToList();

            var received = monthTransactions
                .Where(t => t.Type is InventoryTransactionType.Receipt or InventoryTransactionType.OpeningBalance)
                .Sum(t => t.Quantity);

            var issued = monthTransactions
                .Where(t => t.Type == InventoryTransactionType.Issue)
                .Sum(t => t.Quantity);

            var adjusted = monthTransactions
                .Where(t => t.Type is InventoryTransactionType.PositiveAdjustment or InventoryTransactionType.NegativeAdjustment)
                .Sum(t => t.Type == InventoryTransactionType.PositiveAdjustment ? t.Quantity : -t.Quantity);

            runningBalance += received - issued + adjusted;

            result.Add(new MonthlyMovementDto(monthStart.Year, monthStart.Month, received, issued, adjusted, runningBalance));
        }

        return result;
    }
}
