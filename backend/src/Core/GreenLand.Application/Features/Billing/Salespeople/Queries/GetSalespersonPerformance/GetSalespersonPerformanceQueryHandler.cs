using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Salespeople.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Salespeople.Queries.GetSalespersonPerformance;

/// <summary>Revenue by Salesperson (spec §19) -- the sum of every invoice attributed to this
/// salesperson that has actually been posted (Posted/PartiallyPaid/Paid; a Draft isn't revenue yet,
/// a Voided/Cancelled one never was), for one fiscal period. Commission uses the highest-qualifying
/// <see cref="CommissionRule"/> for that revenue figure if the salesperson has any (the same
/// "highest qualifying tier wins" resolution <c>GetItemPriceQueryHandler</c> already uses for
/// quantity-based price tiers), falling back to their own flat <c>CommissionPercentage</c>
/// unchanged if they have none. Gross Profit by Salesperson (the other §19 metric) is deliberately
/// not built -- it needs a cost basis per invoice line, which needs Inventory Valuation (spec
/// §235.Q), not built this session for the same Inventory-write-path reasons Price Lists' own note
/// already gives.</summary>
public sealed class GetSalespersonPerformanceQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetSalespersonPerformanceQuery, Result<SalespersonPerformanceDto>>
{
    private static readonly SalesInvoiceStatus[] RevenueStatuses =
        [SalesInvoiceStatus.Posted, SalesInvoiceStatus.PartiallyPaid, SalesInvoiceStatus.Paid];

    public async Task<Result<SalespersonPerformanceDto>> Handle(GetSalespersonPerformanceQuery request, CancellationToken cancellationToken)
    {
        var salesperson = await dbContext.Salespeople.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.SalespersonId, cancellationToken);

        if (salesperson is null)
            return Result.Failure<SalespersonPerformanceDto>(Error.NotFound("Salesperson.NotFound", $"Salesperson '{request.SalespersonId}' was not found."));

        var invoices = await dbContext.SalesInvoices.AsNoTracking()
            .Where(i => i.SalespersonId == request.SalespersonId && i.FiscalPeriodId == request.FiscalPeriodId && RevenueStatuses.Contains(i.Status))
            .Select(i => i.BaseAmount)
            .ToListAsync(cancellationToken);

        var revenue = invoices.Sum();

        var rules = await dbContext.CommissionRules.AsNoTracking()
            .Where(r => r.SalespersonId == request.SalespersonId)
            .ToListAsync(cancellationToken);

        var effectiveRate = rules
            .Where(r => r.MinimumRevenue <= revenue)
            .OrderByDescending(r => r.MinimumRevenue)
            .Select(r => (decimal?)r.CommissionPercentage)
            .FirstOrDefault() ?? salesperson.CommissionPercentage;

        var commission = revenue * effectiveRate / 100m;

        return Result.Success(new SalespersonPerformanceDto(
            salesperson.Id, salesperson.Code, salesperson.Name, request.FiscalPeriodId, invoices.Count, revenue, effectiveRate, commission));
    }
}
