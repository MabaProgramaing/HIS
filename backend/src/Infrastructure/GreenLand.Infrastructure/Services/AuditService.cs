using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Infrastructure.Services;

public sealed class AuditService(
    IDbContextFactory<ApplicationDbContext> contextFactory, ICurrentUserService currentUser) : IAuditService
{
    public async Task RecordAsync(
        string eventType,
        string result,
        Guid? actorUserId = null,
        string? actorUsername = null,
        Guid? subjectUserId = null,
        string? ipAddress = null,
        string? metadata = null,
        Guid? patientId = null,
        string? entityType = null,
        Guid? entityId = null,
        string? facility = null,
        Guid? sessionId = null,
        CancellationToken cancellationToken = default)
    {
        // Filled here rather than at each call site (HIS-153). An explicit argument wins -- the four
        // authentication handlers pass the address of an attempt made before anyone is authenticated,
        // and that is the right value for that row. Everything else gets the request in flight, which
        // is how forty call sites gain an origin without forty edits, and how the forty-first cannot
        // be added without one.
        //
        // Both are null outside an HTTP request, which is what a background sweep or a seeder is. That
        // is the honest answer for those rows, not a defect: nothing was "accessed from" anywhere.
        var auditEvent = AuditEvent.Create(
            eventType, result, actorUserId, actorUsername, subjectUserId,
            ipAddress ?? currentUser.IpAddress, metadata, patientId, entityType, entityId, facility,
            sessionId ?? currentUser.SessionId);

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        context.AuditEvents.Add(auditEvent);
        await context.SaveChangesAsync(cancellationToken);
    }
}
