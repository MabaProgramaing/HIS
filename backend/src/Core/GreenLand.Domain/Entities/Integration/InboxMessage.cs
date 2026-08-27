using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Integration;

/// <summary>
/// Inbound idempotency record (spec §40.2): the stable identity of an integration message this
/// module has already processed — an approval outcome, a pharmacy dispense, a clinical consumption
/// event. Re-delivery of the same MessageId returns the recorded result instead of applying a
/// second business effect. Retention must exceed realistic retry/delay windows for critical
/// integrations (spec §40.2).
/// </summary>
public sealed class InboxMessage : AuditableEntity
{
    /// <summary>The producer's idempotency key for this message (spec §40.2).</summary>
    public string MessageId { get; private set; } = null!;

    /// <summary>Which system/contract this message came from, e.g. <c>workflow</c>, <c>pharmacy</c>, <c>emr</c>.</summary>
    public string Source { get; private set; } = null!;

    public string MessageType { get; private set; } = null!;

    public DateTimeOffset ReceivedAt { get; private set; }

    public DateTimeOffset ProcessedAt { get; private set; }

    /// <summary>Hash/summary of the outcome so a replay can return the same answer without re-running the handler.</summary>
    public string? ResultHash { get; private set; }

    private InboxMessage()
    {
    }

    public static InboxMessage Create(
        string messageId, string source, string messageType, DateTimeOffset receivedAt, DateTimeOffset processedAt, string? resultHash = null)
    {
        if (string.IsNullOrWhiteSpace(messageId))
            throw new ArgumentException("Message id is required.", nameof(messageId));

        if (string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("Source is required.", nameof(source));

        if (string.IsNullOrWhiteSpace(messageType))
            throw new ArgumentException("Message type is required.", nameof(messageType));

        return new InboxMessage
        {
            MessageId = messageId.Trim(),
            Source = source.Trim(),
            MessageType = messageType.Trim(),
            ReceivedAt = receivedAt,
            ProcessedAt = processedAt,
            ResultHash = resultHash,
        };
    }
}
