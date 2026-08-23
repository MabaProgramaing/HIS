using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Shared;

/// <summary>A single-use backup code for logging in when the user's authenticator device is unavailable.</summary>
public sealed class MfaRecoveryCode : AuditableEntity
{
    public Guid AppUserId { get; private set; }

    public string CodeHash { get; private set; } = null!;

    public DateTimeOffset? UsedAt { get; private set; }

    public bool IsUsed => UsedAt is not null;

    private MfaRecoveryCode()
    {
    }

    public static MfaRecoveryCode Create(Guid appUserId, string codeHash) =>
        new()
        {
            AppUserId = appUserId,
            CodeHash = codeHash
        };

    public void MarkUsed() => UsedAt = DateTimeOffset.UtcNow;
}
