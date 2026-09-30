using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PromotionsTransfers.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PromotionsTransfers.Queries.ListPromotionHistory;

public sealed class ListPromotionHistoryQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPromotionHistoryQuery, Result<PagedResult<PromotionHistoryDto>>>
{
    public async Task<Result<PagedResult<PromotionHistoryDto>>> Handle(ListPromotionHistoryQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.EmploymentAssignments.AsNoTracking().Where(a => a.ChangeType == AssignmentChangeType.Promotion);

        if (request.EmployeeId is not null)
            query = query.Where(a => a.EmployeeId == request.EmployeeId);

        var joined =
            from a in query
            join e in dbContext.Employees.AsNoTracking() on a.EmployeeId equals e.Id
            join p in dbContext.Positions.AsNoTracking() on a.PositionId equals p.Id
            orderby a.EffectiveFrom descending, a.Id
            select new { a, e, p };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new PromotionHistoryDto(
                x.a.Id, x.a.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.a.PositionId, x.p.Code,
                x.a.EffectiveFrom, x.a.EffectiveTo, x.a.ChangeReason, x.a.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<PromotionHistoryDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
