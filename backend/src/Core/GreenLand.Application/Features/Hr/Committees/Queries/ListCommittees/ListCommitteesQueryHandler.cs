using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Committees.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Committees.Queries.ListCommittees;

public sealed class ListCommitteesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCommitteesQuery, Result<PagedResult<CommitteeDto>>>
{
    public async Task<Result<PagedResult<CommitteeDto>>> Handle(ListCommitteesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Committees.AsNoTracking();

        if (request.IsActive is not null)
            query = query.Where(c => c.IsActive == request.IsActive);

        query = query.OrderBy(c => c.Name).ThenBy(c => c.Id);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(c => new CommitteeDto(c.Id, c.Name, c.Description, c.IsActive, c.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<CommitteeDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
