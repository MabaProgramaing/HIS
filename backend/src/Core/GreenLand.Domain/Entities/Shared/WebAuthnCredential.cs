using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Shared;

/// <summary>A registered passkey (WebAuthn credential) the user can sign in with instead of a password.</summary>
public sealed class WebAuthnCredential : AuditableEntity
{
    public Guid AppUserId { get; private set; }

    public byte[] CredentialId { get; private set; } = null!;

    public byte[] PublicKey { get; private set; } = null!;

    /// <summary>WebAuthn's signature counter is a uint; stored as long since Postgres has no unsigned integer type.</summary>
    public long SignCount { get; private set; }

    public string Nickname { get; private set; } = null!;

    public DateTimeOffset? LastUsedAt { get; private set; }

    private WebAuthnCredential()
    {
    }

    public static WebAuthnCredential Create(Guid appUserId, byte[] credentialId, byte[] publicKey, long signCount, string nickname)
    {
        if (string.IsNullOrWhiteSpace(nickname))
            throw new ArgumentException("Nickname is required.", nameof(nickname));

        return new WebAuthnCredential
        {
            AppUserId = appUserId,
            CredentialId = credentialId,
            PublicKey = publicKey,
            SignCount = signCount,
            Nickname = nickname.Trim()
        };
    }

    public void UpdateSignCount(long newSignCount)
    {
        SignCount = newSignCount;
        LastUsedAt = DateTimeOffset.UtcNow;
    }
}
