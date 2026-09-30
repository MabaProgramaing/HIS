using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Committees.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Committees.Queries.ListCommitteeMeetings;

public sealed class ListCommitteeMeetingsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCommitteeMeetingsQuery, Result<PagedResult<CommitteeMeetingDto>>>
{
    public async Task<Result<PagedResult<CommitteeMeetingDto>>> Handle(ListCommitteeMeetingsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CommitteeMeetings.AsNoTracking();

        if (request.CommitteeId is not null)
            query = query.Where(m => m.CommitteeId == request.CommitteeId);

        if (request.Status is not null)
            query = query.Where(m => m.Status == request.Status);

        var joined =
            from m in query
            join c in dbContext.Committees.AsNoTracking() on m.CommitteeId equals c.Id
            orderby m.ScheduledAt descending, m.Id
            select new { m, c };

        var totalCount = await joined.CountAsync(cancellationToken);

        var page = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var meetingIds = page.Select(x => x.m.Id).ToList();

        var attendeeCounts = await dbContext.CommitteeMeetingAttendees.AsNoTracking()
            .Where(a => meetingIds.Contains(a.CommitteeMeetingId))
            .GroupBy(a => a.CommitteeMeetingId)
            .Select(g => new { CommitteeMeetingId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CommitteeMeetingId, x => x.Count, cancellationToken);

        var items = page
            .Select(x =>
            {
                var attendeeCount = attendeeCounts.GetValueOrDefault(x.m.Id, 0);
                return new CommitteeMeetingDto(
                    x.m.Id, x.m.CommitteeId, x.c.Name, x.m.ScheduledAt, x.m.Status.ToString(), x.m.QuorumRequired,
                    attendeeCount, x.m.IsQuorumMet(attendeeCount), x.m.CreatedAt);
            })
            .ToList();

        return Result.Success(new PagedResult<CommitteeMeetingDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
