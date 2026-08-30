using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Integration.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Integration.Queries.ListIntegrationMessages;

public sealed class ListIntegrationMessagesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListIntegrationMessagesQuery, Result<PagedResult<IntegrationMessageLogDto>>>
{
    public async Task<Result<PagedResult<IntegrationMessageLogDto>>> Handle(
        ListIntegrationMessagesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.OutboxMessages.AsNoTracking().Where(m => IntegrationEventTypes.All.Contains(m.EventType));

        if (!string.IsNullOrWhiteSpace(request.EventType))
            query = query.Where(m => m.EventType == request.EventType);

        if (request.Status is not null)
            query = query.Where(m => m.Status == request.Status);

        if (request.CorrelationId is not null)
            query = query.Where(m => m.CorrelationId == request.CorrelationId);

        if (request.FromDate is not null)
            query = query.Where(m => m.OccurredAt >= request.FromDate);

        if (request.ToDate is not null)
            query = query.Where(m => m.OccurredAt <= request.ToDate);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(m => m.Id)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(m => new IntegrationMessageLogDto(
                m.Id, "HR", m.EventType, m.EventType, m.Payload, m.Status.ToString(),
                m.AttemptCount, m.Error, m.CorrelationId, m.OccurredAt))
            .ToListAsync(cancellationToken);

        var mapped = items
            .Select(i => i with { TargetSystem = IntegrationEventTypes.DisplayTargetSystem.GetValueOrDefault(i.EventType, i.EventType) })
            .ToList();

        return Result.Success(new PagedResult<IntegrationMessageLogDto>(mapped, totalCount, request.PageNumber, request.PageSize));
    }
}
