using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Shared;

public sealed class RefreshToken : AuditableEntity
{
    public Guid AppUserId { get; private set; }

    public string TokenHash { get; private set; } = null!;

    /// <summary>
    /// Shared by every token in one rotation chain, starting from the login that created it.
    /// Lets reuse detection revoke the whole chain in one query instead of walking
    /// ReplacedByTokenHash links.
    /// </summary>
    public Guid FamilyId { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public string? ReplacedByTokenHash { get; private set; }

    public string? CreatedByIp { get; private set; }

    public bool IsActive => RevokedAt is null && DateTimeOffset.UtcNow < ExpiresAt;

    /// <summary>A revoked token presented again was already exchanged for a newer one — a replay signal, not a normal expiry/logout.</summary>
    public bool WasRotatedAway => RevokedAt is not null && ReplacedByTokenHash is not null;

    private RefreshToken()
    {
    }

    public static RefreshToken Create(Guid appUserId, string tokenHash, DateTimeOffset expiresAt, string? createdByIp, Guid? familyId = null) =>
        new()
        {
            AppUserId = appUserId,
            TokenHash = tokenHash,
            FamilyId = familyId ?? Guid.NewGuid(),
            ExpiresAt = expiresAt,
            CreatedByIp = createdByIp
        };

    public void Revoke(string? replacedByTokenHash = null)
    {
        RevokedAt = DateTimeOffset.UtcNow;
        ReplacedByTokenHash = replacedByTokenHash;
    }
}
