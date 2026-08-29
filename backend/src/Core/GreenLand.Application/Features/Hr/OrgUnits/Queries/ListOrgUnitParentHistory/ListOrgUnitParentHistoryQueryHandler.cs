using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.OrgUnits.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.OrgUnits.Queries.ListOrgUnitParentHistory;

public sealed class ListOrgUnitParentHistoryQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListOrgUnitParentHistoryQuery, Result<IReadOnlyList<OrgUnitParentHistoryDto>>>
{
    public async Task<Result<IReadOnlyList<OrgUnitParentHistoryDto>>> Handle(ListOrgUnitParentHistoryQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from h in dbContext.OrgUnitParentHistories.AsNoTracking()
            where h.OrgUnitId == request.OrgUnitId
            join p in dbContext.OrgUnits.AsNoTracking() on h.ParentId equals p.Id into parents
            from p in parents.DefaultIfEmpty()
            orderby h.EffectiveFrom descending
            select new OrgUnitParentHistoryDto(h.Id, h.ParentId, p != null ? p.Name : null, h.EffectiveFrom))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<OrgUnitParentHistoryDto>>(items);
    }
}
