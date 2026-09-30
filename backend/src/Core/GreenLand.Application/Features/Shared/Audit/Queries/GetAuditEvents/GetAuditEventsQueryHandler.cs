using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Audit.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Shared.Audit.Queries.GetAuditEvents;

public sealed class GetAuditEventsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetAuditEventsQuery, Result<PagedResult<AuditEventDto>>>
{
    public async Task<Result<PagedResult<AuditEventDto>>> Handle(GetAuditEventsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.AuditEvents.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.EventType))
            query = query.Where(e => e.EventType == request.EventType);

        if (request.ActorUserId is { } actorUserId)
            query = query.Where(e => e.ActorUserId == actorUserId);

        if (request.SubjectUserId is { } subjectUserId)
            query = query.Where(e => e.SubjectUserId == subjectUserId);

        query = query.OrderByDescending(e => e.OccurredAt).ThenBy(e => e.Id);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(e => new AuditEventDto(
                e.Id, e.OccurredAt, e.EventType, e.ActorUserId, e.ActorUsername, e.SubjectUserId, e.Result, e.IpAddress, e.Metadata))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<AuditEventDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
