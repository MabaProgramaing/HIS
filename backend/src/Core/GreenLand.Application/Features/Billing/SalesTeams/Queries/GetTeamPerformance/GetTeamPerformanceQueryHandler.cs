using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.SalesTeams.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesTeams.Queries.GetTeamPerformance;

/// <summary>Rolls up revenue for a sales team in one fiscal period -- the sum of every posted
/// invoice (same Posted/PartiallyPaid/Paid rule as <c>GetSalespersonPerformanceQueryHandler</c> and
/// <c>GetTerritoryPerformanceQueryHandler</c>) attributed to any salesperson currently assigned to
/// this team.</summary>
public sealed class GetTeamPerformanceQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetTeamPerformanceQuery, Result<TeamPerformanceDto>>
{
    private static readonly SalesInvoiceStatus[] RevenueStatuses =
        [SalesInvoiceStatus.Posted, SalesInvoiceStatus.PartiallyPaid, SalesInvoiceStatus.Paid];

    public async Task<Result<TeamPerformanceDto>> Handle(GetTeamPerformanceQuery request, CancellationToken cancellationToken)
    {
        var team = await dbContext.SalesTeams.AsNoTracking().FirstOrDefaultAsync(t => t.Id == request.SalesTeamId, cancellationToken);

        if (team is null)
            return Result.Failure<TeamPerformanceDto>(Error.NotFound("SalesTeam.NotFound", $"Sales team '{request.SalesTeamId}' was not found."));

        var salespersonIds = await dbContext.Salespeople.AsNoTracking()
            .Where(s => s.SalesTeamId == request.SalesTeamId)
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);

        var invoices = await dbContext.SalesInvoices.AsNoTracking()
            .Where(i => i.SalespersonId != null && salespersonIds.Contains(i.SalespersonId!.Value)
                && i.FiscalPeriodId == request.FiscalPeriodId && RevenueStatuses.Contains(i.Status))
            .Select(i => new { i.SalespersonId, Amount = i.BaseAmount })
            .ToListAsync(cancellationToken);

        var revenue = invoices.Sum(i => i.Amount);

        return Result.Success(new TeamPerformanceDto(
            team.Id, team.Code, team.Name, request.FiscalPeriodId,
            salespersonIds.Count, invoices.Count, revenue));
    }
}
