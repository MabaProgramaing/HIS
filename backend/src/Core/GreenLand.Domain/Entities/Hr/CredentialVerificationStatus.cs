namespace GreenLand.Domain.Entities.Hr;

/// <summary>Overall status of a <see cref="Credential"/> (spec §22).</summary>
public enum CredentialVerificationStatus
{
    Draft = 1,
    PendingVerification = 2,
    Verified = 3,
    Rejected = 4,
    Expiring = 5,
    Expired = 6,
    Suspended = 7,
    Revoked = 8
}
