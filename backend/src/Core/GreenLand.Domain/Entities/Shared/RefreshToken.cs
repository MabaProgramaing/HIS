using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Shared;

public sealed class RefreshToken : AuditableEntity
{
    public Guid AppUserId { get; private set; }

    public string TokenHash { get; private set; } = null!;

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public string? ReplacedByTokenHash { get; private set; }

    public string? CreatedByIp { get; private set; }

    public bool IsActive => RevokedAt is null && DateTimeOffset.UtcNow < ExpiresAt;

    private RefreshToken()
    {
    }

    public static RefreshToken Create(Guid appUserId, string tokenHash, DateTimeOffset expiresAt, string? createdByIp) =>
        new()
        {
            AppUserId = appUserId,
            TokenHash = tokenHash,
            ExpiresAt = expiresAt,
            CreatedByIp = createdByIp
        };

    public void Revoke(string? replacedByTokenHash = null)
    {
        RevokedAt = DateTimeOffset.UtcNow;
        ReplacedByTokenHash = replacedByTokenHash;
    }
}
