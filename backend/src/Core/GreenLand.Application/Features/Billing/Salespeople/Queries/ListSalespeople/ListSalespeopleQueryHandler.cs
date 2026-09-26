using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Salespeople.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Salespeople.Queries.ListSalespeople;

public sealed class ListSalespeopleQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSalespeopleQuery, Result<IReadOnlyList<SalespersonDto>>>
{
    public async Task<Result<IReadOnlyList<SalespersonDto>>> Handle(ListSalespeopleQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Salespeople.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(s => s.IsActive);

        var salespeople = await query.OrderBy(s => s.Code).ToListAsync(cancellationToken);

        var territoryIds = salespeople.Where(s => s.SalesTerritoryId is not null).Select(s => s.SalesTerritoryId!.Value).Distinct().ToList();
        var territoriesById = await dbContext.SalesTerritories.AsNoTracking()
            .Where(t => territoryIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Code, cancellationToken);

        var teamIds = salespeople.Where(s => s.SalesTeamId is not null).Select(s => s.SalesTeamId!.Value).Distinct().ToList();
        var teamsById = await dbContext.SalesTeams.AsNoTracking()
            .Where(t => teamIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Code, cancellationToken);

        var dtos = salespeople
            .Select(s => new SalespersonDto(
                s.Id, s.Code, s.Name, s.Email, s.CommissionPercentage,
                s.SalesTerritoryId, s.SalesTerritoryId is { } terrId ? territoriesById[terrId] : null,
                s.SalesTeamId, s.SalesTeamId is { } teamId ? teamsById[teamId] : null,
                s.IsActive))
            .ToList();

        return Result.Success<IReadOnlyList<SalespersonDto>>(dtos);
    }
}
