using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Timeline.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Timeline.Queries.GetPatientTimeline;

public sealed class GetPatientTimelineQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPatientTimelineQuery, Result<CursorPagedResult<ClinicalTimelineEventDto>>>
{
    public async Task<Result<CursorPagedResult<ClinicalTimelineEventDto>>> Handle(GetPatientTimelineQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ClinicalTimelineEvents.AsNoTracking().Where(e => e.PatientId == request.PatientId);

        if (request.FromDate is not null)
            query = query.Where(e => e.EventTime >= request.FromDate);

        if (request.ToDate is not null)
            query = query.Where(e => e.EventTime <= request.ToDate);

        if (!string.IsNullOrWhiteSpace(request.EventType))
            query = query.Where(e => e.EventType == request.EventType);

        if (!string.IsNullOrWhiteSpace(request.EventTypePrefix))
            query = query.Where(e => e.EventType.StartsWith(request.EventTypePrefix));

        if (request.AfterId is not null)
        {
            var afterEvent = await dbContext.ClinicalTimelineEvents.AsNoTracking()
                .Where(e => e.Id == request.AfterId)
                .Select(e => new { e.EventTime, e.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterEvent is not null)
            {
                query = query.Where(e => e.EventTime < afterEvent.EventTime
                    || (e.EventTime == afterEvent.EventTime && e.Id.CompareTo(afterEvent.Id) > 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var events = await query
            .OrderByDescending(e => e.EventTime).ThenBy(e => e.Id)
            .Take(pageSize + 1)
            .Select(e => new ClinicalTimelineEventDto(
                e.Id,
                e.PatientId,
                e.EncounterId,
                e.EventType,
                e.EventTime,
                e.Summary,
                e.SummaryKey,
                e.SummaryParams,
                e.SourceEntityType,
                e.SourceEntityId,
                e.ProviderId,
                e.Facility,
                e.Department))
            .ToListAsync(cancellationToken);

        var hasMore = events.Count > pageSize;
        var pageItems = hasMore ? events.Take(pageSize).ToList() : events;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<ClinicalTimelineEventDto>(pageItems, nextCursor));
    }
}
