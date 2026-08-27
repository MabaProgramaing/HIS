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
        var query = dbContext.IntegrationMessageLogs.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.EventType))
            query = query.Where(m => m.EventType == request.EventType);

        if (request.Status is not null)
            query = query.Where(m => m.Status == request.Status);

        if (request.CorrelationId is not null)
            query = query.Where(m => m.CorrelationId == request.CorrelationId);

        if (request.FromDate is not null)
            query = query.Where(m => m.OccurredAtUtc >= request.FromDate);

        if (request.ToDate is not null)
            query = query.Where(m => m.OccurredAtUtc <= request.ToDate);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(m => m.OccurredAtUtc)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(m => new IntegrationMessageLogDto(
                m.Id, m.SourceSystem, m.TargetSystem, m.EventType, m.Payload, m.Status.ToString(),
                m.RetryCount, m.ErrorMessage, m.CorrelationId, m.OccurredAtUtc))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<IntegrationMessageLogDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
