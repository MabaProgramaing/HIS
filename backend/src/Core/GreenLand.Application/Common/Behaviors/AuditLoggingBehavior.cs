using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Common.Behaviors;

/// <summary>
/// Writes one AuditLog row for any command implementing IAuditableAction, but only after it
/// succeeds -- a request that throws or returns a failed Result leaves no trace here (MediatR
/// exceptions propagate past this behavior untouched; ExceptionHandlingBehavior, registered
/// outermost, is what turns those into a Result at the API boundary).
///
/// Registration order (see DependencyInjection.cs) is what makes this genuinely trustworthy:
/// this behavior is registered AFTER TransactionBehavior, which makes it the more deeply nested
/// behavior. MediatR's AddOpenBehavior wraps behaviors in registration order (first registered =
/// outermost), so by the time control reaches this behavior's Handle, TransactionBehavior has
/// already opened the DB transaction and is waiting on this behavior's next() to return. This
/// behavior calls next() first, and -- only on success -- adds the AuditLog row to the SAME
/// IApplicationDbContext instance used by the rest of the request (constructor-injected, same as
/// TransactionBehavior's IUnitOfWork; both resolve to the one scoped ApplicationDbContext) and calls
/// SaveChangesAsync before returning. Because that SaveChangesAsync runs before this behavior's
/// Handle returns control back up to TransactionBehavior, the audit row is written and flushed
/// strictly inside the still-open transaction: if TransactionBehavior subsequently rolls back for any
/// reason, the audit row rolls back with it, and if it commits, the audit row commits with it. This
/// is the deliberate opposite of AuditEvent/IAuditService, which intentionally uses its own
/// short-lived DbContext specifically so security events survive a rolled-back business transaction.
/// </summary>
public sealed class AuditLoggingBehavior<TRequest, TResponse>(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request is not IAuditableAction auditableAction)
            return await next(cancellationToken);

        var response = await next(cancellationToken);

        if (!response.IsSuccess)
            return response;

        var entityId = auditableAction.EntityId ?? TryExtractEntityIdFromResponse(response);

        // The most specific summary available: read after the fact, stated by the request, or generic.
        var summary = (request is IAuditSummaryProvider provider ? await provider.SummarizeAsync(dbContext, cancellationToken) : null)
            ?? auditableAction.Summary
            ?? $"{typeof(TRequest).Name} executed successfully.";

        var auditLog = AuditLog.Create(
            currentUser.UserId,
            currentUser.Username,
            typeof(TRequest).Name,
            summary,
            auditableAction.EntityName,
            entityId);

        dbContext.AuditLogs.Add(auditLog);
        await dbContext.SaveChangesAsync(cancellationToken);

        return response;
    }

    /// <summary>
    /// Best-effort fallback when the command didn't already know its target id up front (e.g. a
    /// Create command whose id is only assigned by the handler): if TResponse is a Result&lt;Guid&gt;,
    /// its Value is exactly the id the handler just created.
    /// </summary>
    private static string? TryExtractEntityIdFromResponse(TResponse response)
    {
        if (response is Result<Guid> guidResult)
            return guidResult.Value.ToString();

        return null;
    }
}
