using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.SalesTerritories.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesTerritories.Queries.GetTerritoryPerformance;

/// <summary>Rolls up revenue for a sales territory in one fiscal period -- the sum of every posted
/// invoice (same Posted/PartiallyPaid/Paid rule as <c>GetSalespersonPerformanceQueryHandler</c>)
/// attributed to any salesperson currently assigned to this territory.</summary>
public sealed class GetTerritoryPerformanceQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetTerritoryPerformanceQuery, Result<TerritoryPerformanceDto>>
{
    private static readonly SalesInvoiceStatus[] RevenueStatuses =
        [SalesInvoiceStatus.Posted, SalesInvoiceStatus.PartiallyPaid, SalesInvoiceStatus.Paid];

    public async Task<Result<TerritoryPerformanceDto>> Handle(GetTerritoryPerformanceQuery request, CancellationToken cancellationToken)
    {
        var territory = await dbContext.SalesTerritories.AsNoTracking().FirstOrDefaultAsync(t => t.Id == request.SalesTerritoryId, cancellationToken);

        if (territory is null)
            return Result.Failure<TerritoryPerformanceDto>(Error.NotFound("SalesTerritory.NotFound", $"Sales territory '{request.SalesTerritoryId}' was not found."));

        var salespersonIds = await dbContext.Salespeople.AsNoTracking()
            .Where(s => s.SalesTerritoryId == request.SalesTerritoryId)
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);

        var invoices = await dbContext.SalesInvoices.AsNoTracking()
            .Where(i => i.SalespersonId != null && salespersonIds.Contains(i.SalespersonId!.Value)
                && i.FiscalPeriodId == request.FiscalPeriodId && RevenueStatuses.Contains(i.Status))
            .Select(i => new { i.SalespersonId, Amount = i.BaseAmount })
            .ToListAsync(cancellationToken);

        var revenue = invoices.Sum(i => i.Amount);

        return Result.Success(new TerritoryPerformanceDto(
            territory.Id, territory.Code, territory.Name, request.FiscalPeriodId,
            salespersonIds.Count, invoices.Count, revenue));
    }
}
