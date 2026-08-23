namespace GreenLand.Application.Common.Messaging;

/// <summary>
/// Opts a command out of TransactionBehavior's commit-on-success/rollback-on-failure wrapping.
/// Use only when the handler has security-relevant side effects (e.g. failed-login counters,
/// refresh-token reuse revocation) that must persist even when it ultimately returns a failure
/// Result — otherwise the automatic rollback silently discards them.
/// </summary>
public interface ISkipTransaction;
