using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Integrations.ClientApplications.Queries.ListIntegrationAudit;

public sealed class ListIntegrationAuditQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListIntegrationAuditQuery, Result<IReadOnlyList<IntegrationAuditEntryDto>>>
{
    public async Task<Result<IReadOnlyList<IntegrationAuditEntryDto>>> Handle(
        ListIntegrationAuditQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.IntegrationAuditEntries.AsNoTracking();

        if (request.ClientApplicationId is { } id)
            query = query.Where(e => e.ClientApplicationId == id);

        // Ordered client-side: the SQLite test fixture cannot ORDER BY a DateTimeOffset column.
        var entries = (await query.ToListAsync(cancellationToken))
            .OrderByDescending(e => e.OccurredAt)
            .Take(Math.Clamp(request.Limit, 1, 500))
            .Select(e => new IntegrationAuditEntryDto(
                e.Id, e.ClientApplicationId, e.ApiKeyId, e.Event.ToString(), e.Detail, e.Actor, e.IpAddress, e.OccurredAt))
            .ToList();

        return Result.Success<IReadOnlyList<IntegrationAuditEntryDto>>(entries);
    }
}
