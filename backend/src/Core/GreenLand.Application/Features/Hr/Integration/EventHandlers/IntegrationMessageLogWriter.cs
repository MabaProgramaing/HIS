using System.Text.Json;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Integration.EventHandlers;

/// <summary>
/// Shared by every Integration Hub domain-event handler below so the "serialize payload, add a
/// row, save" shape lives in exactly one place instead of copy-pasted 7 times. Each call is its own
/// <see cref="IApplicationDbContext.SaveChangesAsync"/> -- a second, separate transaction from the one
/// that raised the domain event, exactly like <c>EncounterOpenedDomainEventHandler</c>.
/// </summary>
internal static class IntegrationMessageLogWriter
{
    private const string SourceSystem = "HR";

    public static async Task WriteAsync(
        IApplicationDbContext dbContext,
        string targetSystem,
        string eventType,
        object payload,
        DateTimeOffset occurredAtUtc,
        CancellationToken cancellationToken)
    {
        var log = IntegrationMessageLog.Create(
            SourceSystem, targetSystem, eventType, JsonSerializer.Serialize(payload), Guid.NewGuid(), occurredAtUtc);

        dbContext.IntegrationMessageLogs.Add(log);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
