namespace GreenLand.Domain.Entities.Integration;

/// <summary>What happened to a client application or one of its credentials (spec §99 Integration Audit).</summary>
public enum IntegrationAuditEvent
{
    ApplicationCreated = 1,
    ApplicationUpdated = 2,
    ApplicationDeactivated = 3,
    ApplicationReactivated = 4,
    KeyIssued = 5,
    KeyRotated = 6,
    KeyRevoked = 7,

    /// <summary>A request presented a real key prefix with the wrong secret, or a key that is revoked/expired.</summary>
    AuthenticationFailed = 8,

    /// <summary>A valid key was used against something its scopes do not allow.</summary>
    ScopeDenied = 9,

    WebhookCreated = 10,
    WebhookUpdated = 11,
    WebhookDeactivated = 12,
    WebhookReactivated = 13,
    WebhookSecretRotated = 14,
    WebhookDeliveryRequeued = 15,
}
