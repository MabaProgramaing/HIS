using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.SalesTeams.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesTeams.Queries.ListSalesTeams;

public sealed class ListSalesTeamsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSalesTeamsQuery, Result<IReadOnlyList<SalesTeamDto>>>
{
    public async Task<Result<IReadOnlyList<SalesTeamDto>>> Handle(ListSalesTeamsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.SalesTeams.AsNoTracking().AsQueryable();

        if (!request.IncludeInactive)
            query = query.Where(t => t.IsActive);

        var teams = await query
            .OrderBy(t => t.Code)
            .Select(t => new SalesTeamDto(t.Id, t.Code, t.Name, t.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<SalesTeamDto>>(teams);
    }
}
