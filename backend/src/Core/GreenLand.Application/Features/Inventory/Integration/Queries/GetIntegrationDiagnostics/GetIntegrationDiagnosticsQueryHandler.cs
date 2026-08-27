using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Integration;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Integration.Queries.GetIntegrationDiagnostics;

public sealed class GetIntegrationDiagnosticsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetIntegrationDiagnosticsQuery, Result<IntegrationDiagnosticsDto>>
{
    public async Task<Result<IntegrationDiagnosticsDto>> Handle(
        GetIntegrationDiagnosticsQuery request, CancellationToken cancellationToken)
    {
        var counts = await dbContext.OutboxMessages.AsNoTracking()
            .GroupBy(m => m.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var recent = await dbContext.OutboxMessages.AsNoTracking()
            .OrderByDescending(m => m.Id)
            .Take(50)
            .Select(m => new OutboxMessageSummaryDto(
                m.EventId, m.EventType, m.AggregateType, m.AggregateId, m.CorrelationId,
                m.Status.ToString(), m.AttemptCount, m.OccurredAt, m.LastAttemptAt, m.Error))
            .ToListAsync(cancellationToken);

        var failed = await dbContext.OutboxMessages.AsNoTracking()
            .Where(m => m.Status == OutboxMessageStatus.Failed)
            .OrderByDescending(m => m.Id)
            .Take(50)
            .Select(m => new OutboxMessageSummaryDto(
                m.EventId, m.EventType, m.AggregateType, m.AggregateId, m.CorrelationId,
                m.Status.ToString(), m.AttemptCount, m.OccurredAt, m.LastAttemptAt, m.Error))
            .ToListAsync(cancellationToken);

        var references = await dbContext.ExternalProcessReferences.AsNoTracking()
            .OrderByDescending(r => r.Id)
            .Take(100)
            .Select(r => new ExternalProcessReferenceSummaryDto(
                r.Id, r.InventoryEntityType, r.InventoryEntityId, r.ProcessCode,
                r.WorkflowInstanceId, r.Status.ToString(), r.LinkedAt, r.OutcomeAt))
            .ToListAsync(cancellationToken);

        var dto = new IntegrationDiagnosticsDto(
            counts.FirstOrDefault(c => c.Status == OutboxMessageStatus.Pending)?.Count ?? 0,
            counts.FirstOrDefault(c => c.Status == OutboxMessageStatus.Failed)?.Count ?? 0,
            counts.FirstOrDefault(c => c.Status == OutboxMessageStatus.Published)?.Count ?? 0,
            recent,
            failed,
            references);

        return Result.Success(dto);
    }
}
