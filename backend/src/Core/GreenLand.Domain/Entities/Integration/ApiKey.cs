using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Integration;

/// <summary>
/// One credential for a <see cref="ClientApplication"/> (spec §99 API Keys, Key Rotation, Key Revocation).
/// The secret is never stored: only a hash of the full key, plus a short non-secret prefix used to find the
/// row. The full key is shown once, at issue, and cannot be recovered afterwards -- losing it means issuing a
/// new one, exactly as a lost password does.
/// </summary>
public sealed class ApiKey : AuditableEntity
{
    public Guid ClientApplicationId { get; private set; }

    /// <summary>Non-secret identifier, e.g. what a person reads out to say which key they mean.</summary>
    public string KeyPrefix { get; private set; } = null!;

    /// <summary>SHA-256 of the full key, hex. The key is 256 bits of randomness, so a fast hash is sound.</summary>
    public string KeyHash { get; private set; } = null!;

    public string? Label { get; private set; }

    public DateTimeOffset IssuedAt { get; private set; }

    public DateTimeOffset? ExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public string? RevokedBy { get; private set; }

    public string? RevokedReason { get; private set; }

    public DateTimeOffset? LastUsedAt { get; private set; }

    private ApiKey()
    {
    }

    public static ApiKey Issue(
        Guid clientApplicationId, string keyPrefix, string keyHash, string? label, DateTimeOffset issuedAt, DateTimeOffset? expiresAt)
    {
        if (clientApplicationId == Guid.Empty)
            throw new ArgumentException("Client application is required.", nameof(clientApplicationId));

        if (string.IsNullOrWhiteSpace(keyPrefix))
            throw new ArgumentException("Key prefix is required.", nameof(keyPrefix));

        if (string.IsNullOrWhiteSpace(keyHash))
            throw new ArgumentException("Key hash is required.", nameof(keyHash));

        if (expiresAt is { } expiry && expiry <= issuedAt)
            throw new ArgumentException("A key cannot expire before it is issued.", nameof(expiresAt));

        return new ApiKey
        {
            ClientApplicationId = clientApplicationId,
            KeyPrefix = keyPrefix,
            KeyHash = keyHash,
            Label = string.IsNullOrWhiteSpace(label) ? null : label.Trim(),
            IssuedAt = issuedAt,
            ExpiresAt = expiresAt,
        };
    }

    public bool IsRevoked => RevokedAt is not null;

    public bool IsUsable(DateTimeOffset now) => !IsRevoked && (ExpiresAt is null || ExpiresAt > now);

    public void Revoke(string reason, string revokedBy, DateTimeOffset at)
    {
        if (IsRevoked)
            throw new InvalidOperationException("The key has already been revoked.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required to revoke a key.", nameof(reason));

        RevokedAt = at;
        RevokedBy = revokedBy;
        RevokedReason = reason.Trim();
    }

    /// <summary>
    /// Brings an existing key's expiry forward -- the grace window during rotation, so callers still holding the
    /// old key have time to switch. Never extends a key: rotation must not make an old credential live longer.
    /// </summary>
    public void ExpireNoLaterThan(DateTimeOffset at)
    {
        if (ExpiresAt is null || at < ExpiresAt)
            ExpiresAt = at;
    }

    public void RecordUse(DateTimeOffset at) => LastUsedAt = at;
}
