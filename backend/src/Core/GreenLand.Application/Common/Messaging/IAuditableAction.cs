namespace GreenLand.Application.Common.Messaging;

/// <summary>
/// Implemented by a command to opt it into the cross-entity activity log: AuditLoggingBehavior
/// writes one AuditLog row after the command succeeds. A request that doesn't implement this
/// interface passes through the behavior unchecked -- in particular ALL queries, since logging read
/// access is explicitly out of scope for this log (see AuditEvent/IAuditService for the separate
/// security-audit trail that does track sensitive reads such as patient break-glass access).
/// EntityName is a short best-effort label ("Warehouse", "InventoryTransaction", ...) used for
/// filtering; EntityId lets the behavior read the specific record affected, when the command
/// naturally targets one (nullable because some commands, e.g. creating a transfer with several
/// lines, don't have a single obvious id until the handler runs).
/// </summary>
public interface IAuditableAction
{
    string EntityName { get; }

    /// <summary>Best-effort id of the primarily affected record, if the request itself carries one up front.</summary>
    string? EntityId => null;

    /// <summary>
    /// What the row should say, where the request itself can say it ("Approve purchase order …");
    /// null keeps the generic "executed successfully". A command that needs the outcome -- the
    /// order's total, the adjustment's value -- implements <see cref="IAuditSummaryProvider"/> instead.
    /// </summary>
    string? Summary => null;
}

/// <summary>
/// A command whose audit summary is worth a read after it ran: the behaviour calls this once the
/// handler has succeeded, on the same context, so the row can carry the figure that matters (a
/// purchase order's net total and supplier on approval, an adjustment's value on posting, the lines
/// awarded on an RFQ). Null falls back to <see cref="IAuditableAction.Summary"/>.
/// </summary>
public interface IAuditSummaryProvider
{
    Task<string?> SummarizeAsync(Interfaces.IApplicationDbContext dbContext, CancellationToken cancellationToken);
}
