namespace GreenLand.Application.Common.Integration;

/// <summary>
/// Inbound idempotency guard (spec §40.2). Every handler that applies an outcome/command received
/// from another system checks <see cref="AlreadyProcessedAsync"/> first and records
/// <see cref="MarkProcessedAsync"/> in the same transaction as the business effect, so a replay of
/// the same message never creates a second inventory transaction or state change.
/// </summary>
public interface IInboxGuard
{
    Task<bool> AlreadyProcessedAsync(string messageId, string source, CancellationToken cancellationToken = default);

    Task MarkProcessedAsync(
        string messageId, string source, string messageType, string? resultHash = null, CancellationToken cancellationToken = default);
}
