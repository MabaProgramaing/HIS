using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Integration;

/// <summary>
/// An address a client application wants told when something happens in Billing (spec §98 Webhooks). It
/// belongs to a <see cref="ClientApplication"/> so the same scopes that limit what the application may read
/// limit what it may be told: the application layer refuses an event whose data the application could not
/// have fetched through the API.
///
/// The signing secret is never stored. It is derived from a server-side key, the subscription id and
/// <see cref="SecretVersion"/>, so rotating it is just incrementing the version, and there is nothing at rest
/// to leak from a database backup.
/// </summary>
public sealed class WebhookSubscription : AuditableEntity
{
    public Guid ClientApplicationId { get; private set; }

    public string Url { get; private set; } = null!;

    public string? Description { get; private set; }

    /// <summary>Comma-separated event types, e.g. <c>billing.sales-invoice.posted</c>.</summary>
    public string EventTypeList { get; private set; } = string.Empty;

    public IReadOnlyList<string> EventTypes => EventTypeList.Split(',', StringSplitOptions.RemoveEmptyEntries);

    public bool IsActive { get; private set; } = true;

    public int SecretVersion { get; private set; } = 1;

    private WebhookSubscription()
    {
    }

    public static WebhookSubscription Create(Guid clientApplicationId, string url, string? description, IEnumerable<string> eventTypes)
    {
        if (clientApplicationId == Guid.Empty)
            throw new ArgumentException("Client application is required.", nameof(clientApplicationId));

        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("A webhook needs a URL.", nameof(url));

        var subscription = new WebhookSubscription
        {
            ClientApplicationId = clientApplicationId,
            Url = url.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
        };

        subscription.SetEventTypes(eventTypes);

        return subscription;
    }

    public void Update(string url, string? description, IEnumerable<string> eventTypes)
    {
        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("A webhook needs a URL.", nameof(url));

        Url = url.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        SetEventTypes(eventTypes);
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;

    /// <summary>Invalidates the current secret: the next delivery is signed with a new one.</summary>
    public void RotateSecret() => SecretVersion++;

    public bool Wants(string eventType) => IsActive && EventTypes.Contains(eventType, StringComparer.Ordinal);

    private void SetEventTypes(IEnumerable<string> eventTypes)
    {
        var distinct = eventTypes
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => t.Trim())
            .Distinct(StringComparer.Ordinal)
            .OrderBy(t => t, StringComparer.Ordinal)
            .ToList();

        if (distinct.Count == 0)
            throw new ArgumentException("A webhook must listen for at least one event type.", nameof(eventTypes));

        if (distinct.Any(t => t.Contains(',')))
            throw new ArgumentException("An event type cannot contain a comma.", nameof(eventTypes));

        EventTypeList = string.Join(',', distinct);
    }
}
