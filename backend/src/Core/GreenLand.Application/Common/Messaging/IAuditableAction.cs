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
}
