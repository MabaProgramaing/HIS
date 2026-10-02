using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Integration;

/// <summary>An append-only record of security-relevant integration activity. Never edited or deleted.</summary>
public sealed class IntegrationAuditEntry : AuditableEntity
{
    public Guid? ClientApplicationId { get; private set; }

    public Guid? ApiKeyId { get; private set; }

    public IntegrationAuditEvent Event { get; private set; }

    public string Detail { get; private set; } = null!;

    /// <summary>The person who acted, or null when the actor was the client application itself.</summary>
    public string? Actor { get; private set; }

    public string? IpAddress { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    private IntegrationAuditEntry()
    {
    }

    public static IntegrationAuditEntry Record(
        IntegrationAuditEvent @event, string detail, DateTimeOffset occurredAt,
        Guid? clientApplicationId = null, Guid? apiKeyId = null, string? actor = null, string? ipAddress = null)
    {
        if (string.IsNullOrWhiteSpace(detail))
            throw new ArgumentException("An audit entry needs a description.", nameof(detail));

        return new IntegrationAuditEntry
        {
            Event = @event,
            Detail = detail.Length > 1000 ? detail[..1000] : detail,
            OccurredAt = occurredAt,
            ClientApplicationId = clientApplicationId,
            ApiKeyId = apiKeyId,
            Actor = actor,
            IpAddress = ipAddress,
        };
    }
}
