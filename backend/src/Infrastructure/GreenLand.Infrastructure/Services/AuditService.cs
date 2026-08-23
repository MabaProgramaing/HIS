using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Infrastructure.Services;

public sealed class AuditService(IDbContextFactory<ApplicationDbContext> contextFactory) : IAuditService
{
    public async Task RecordAsync(
        string eventType,
        string result,
        Guid? actorUserId = null,
        string? actorUsername = null,
        Guid? subjectUserId = null,
        string? ipAddress = null,
        string? metadata = null,
        CancellationToken cancellationToken = default)
    {
        var auditEvent = AuditEvent.Create(eventType, result, actorUserId, actorUsername, subjectUserId, ipAddress, metadata);

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        context.AuditEvents.Add(auditEvent);
        await context.SaveChangesAsync(cancellationToken);
    }
}
