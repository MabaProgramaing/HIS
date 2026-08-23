using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Shared;

/// <summary>
/// One row per refresh-token rotation family (see RefreshToken.FamilyId, which is assigned this
/// entity's Id at creation) — the user-facing "this is one signed-in device" concept. Device/network
/// metadata here is a contextual signal for the user's own session list, not a security credential:
/// User-Agent and even the observed IP are attacker-influenceable and must never be trusted as proof
/// of identity, only displayed and used for coarse anomaly hints.
/// </summary>
public sealed class Session : AuditableEntity
{
    public Guid AppUserId { get; private set; }

    public SessionStatus Status { get; private set; }

    public DateTimeOffset AuthenticatedAtUtc { get; private set; }

    public DateTimeOffset LastSeenAtUtc { get; private set; }

    /// <summary>Hard cap independent of the sliding refresh-token expiry — forces a full re-login even under continuous activity.</summary>
    public DateTimeOffset AbsoluteExpiresAtUtc { get; private set; }

    public string? InitialClientIp { get; private set; }

    public string? LastClientIp { get; private set; }

    public string? InitialUserAgent { get; private set; }

    public string? Browser { get; private set; }

    public string? BrowserVersion { get; private set; }

    public string? OperatingSystem { get; private set; }

    public string? OperatingSystemVersion { get; private set; }

    public SessionDeviceType DeviceType { get; private set; }

    public DateTimeOffset? RevokedAtUtc { get; private set; }

    public SessionRevokedBy? RevokedBy { get; private set; }

    public string? RevocationReason { get; private set; }

    public DateTimeOffset? CompromisedAtUtc { get; private set; }

    public bool MfaCompleted { get; private set; }

    /// <summary>"password", "password+totp", or "passkey" — the method that established this session, not a full authn-context claim taxonomy.</summary>
    public string AuthenticationMethod { get; private set; } = null!;

    /// <summary>Status alone isn't authoritative for a live check — a Session that never got revoked can still have aged past its absolute cap.</summary>
    public bool IsActive => Status == SessionStatus.Active && DateTimeOffset.UtcNow < AbsoluteExpiresAtUtc;

    private Session()
    {
    }

    public static Session Create(
        Guid appUserId,
        string? clientIp,
        string? userAgent,
        string? browser,
        string? browserVersion,
        string? operatingSystem,
        string? operatingSystemVersion,
        SessionDeviceType deviceType,
        TimeSpan absoluteTimeout,
        string authenticationMethod,
        bool mfaCompleted)
    {
        var now = DateTimeOffset.UtcNow;

        return new Session
        {
            AppUserId = appUserId,
            Status = SessionStatus.Active,
            AuthenticatedAtUtc = now,
            LastSeenAtUtc = now,
            AbsoluteExpiresAtUtc = now.Add(absoluteTimeout),
            InitialClientIp = clientIp,
            LastClientIp = clientIp,
            InitialUserAgent = Truncate(userAgent, 512),
            Browser = browser,
            BrowserVersion = browserVersion,
            OperatingSystem = operatingSystem,
            OperatingSystemVersion = operatingSystemVersion,
            DeviceType = deviceType,
            AuthenticationMethod = authenticationMethod,
            MfaCompleted = mfaCompleted
        };
    }

    /// <summary>Models the "touch" state transition; the high-frequency production write path uses a bulk update that bypasses change-tracking instead of loading/calling this (see RefreshAccessTokenCommandHandler).</summary>
    public void RecordActivity(string? clientIp)
    {
        LastSeenAtUtc = DateTimeOffset.UtcNow;

        if (clientIp is not null)
            LastClientIp = clientIp;
    }

    /// <summary>Idempotent: revoking an already-revoked or compromised session is a safe no-op, not an error.</summary>
    public void Revoke(SessionRevokedBy revokedBy, string? reason)
    {
        if (Status != SessionStatus.Active)
            return;

        Status = SessionStatus.Revoked;
        RevokedAtUtc = DateTimeOffset.UtcNow;
        RevokedBy = revokedBy;
        RevocationReason = reason;
    }

    public void MarkCompromised(string? reason)
    {
        Status = SessionStatus.Compromised;
        RevokedAtUtc = DateTimeOffset.UtcNow;
        RevokedBy = SessionRevokedBy.User;
        RevocationReason = reason;
        CompromisedAtUtc = DateTimeOffset.UtcNow;
    }

    private static string? Truncate(string? value, int maxLength) =>
        string.IsNullOrEmpty(value) || value.Length <= maxLength ? value : value[..maxLength];
}
