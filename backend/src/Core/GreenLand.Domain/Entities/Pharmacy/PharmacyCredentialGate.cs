using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>Why a pharmacist's operational permissions are suspended (spec §42; HIS-098).</summary>
public enum PharmacySuspensionReason
{
    /// <summary>A professional licence expired. The date it expired is the date it bites.</summary>
    CredentialExpired = 1,

    /// <summary>The licence was suspended or revoked by its issuing authority.</summary>
    CredentialWithdrawn = 2,

    /// <summary>Employment ended.</summary>
    EmploymentEnded = 3,

    /// <summary>A pharmacy manager suspended somebody by hand, with a reason.</summary>
    Manual = 4,
}

/// <summary>
/// A pharmacist who may not verify or dispense, and from when (spec §42; HIS-098).
///
/// Effective-dated rather than immediate, because the two things this records are not the same. A
/// licence expires on a date — a notice that arrives three days late must bite on the expiry, not on
/// the day the message was processed, or the system quietly blesses three days of work nobody was
/// licensed for. Employment ends when HR says it ends.
///
/// This does not edit the user's roles. Permissions are a job title; this is a fact about a person on
/// a date, and burning it into the role table would lose the reason and make lifting it a guess.
/// </summary>
public sealed class PharmacyPermissionSuspension : AuditableEntity
{
    public Guid AppUserId { get; private set; }

    public PharmacySuspensionReason Reason { get; private set; }

    /// <summary>The day it starts to bite. May be in the past when the notice arrived late.</summary>
    public DateOnly EffectiveFrom { get; private set; }

    /// <summary>The HR credential behind it, where there is one.</summary>
    public Guid? CredentialId { get; private set; }

    public Guid? EmployeeId { get; private set; }

    public string? Note { get; private set; }

    public DateTimeOffset? LiftedAt { get; private set; }

    public Guid? LiftedByUserId { get; private set; }

    public string? LiftNote { get; private set; }

    public bool IsLifted => LiftedAt is not null;

    private PharmacyPermissionSuspension()
    {
    }

    public static PharmacyPermissionSuspension Raise(
        Guid appUserId,
        PharmacySuspensionReason reason,
        DateOnly effectiveFrom,
        Guid? credentialId = null,
        Guid? employeeId = null,
        string? note = null)
    {
        if (appUserId == Guid.Empty)
            throw new ArgumentException("A user is required.", nameof(appUserId));

        if (reason is PharmacySuspensionReason.Manual && string.IsNullOrWhiteSpace(note))
            throw new ArgumentException("Suspending somebody by hand requires a reason.", nameof(note));

        return new PharmacyPermissionSuspension
        {
            AppUserId = appUserId,
            Reason = reason,
            EffectiveFrom = effectiveFrom,
            CredentialId = credentialId,
            EmployeeId = employeeId,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
        };
    }

    /// <summary>
    /// Lifts the suspension — a licence renewed, a rehire. The reason is required: a block removed
    /// with no explanation is the audit question nobody can answer a year later.
    /// </summary>
    public void Lift(Guid liftedByUserId, DateTimeOffset liftedAt, string liftNote)
    {
        if (liftedByUserId == Guid.Empty)
            throw new ArgumentException("A lifting user is required.", nameof(liftedByUserId));

        if (string.IsNullOrWhiteSpace(liftNote))
            throw new ArgumentException("Lifting a suspension requires a reason.", nameof(liftNote));

        if (IsLifted)
            throw new InvalidOperationException("This suspension was already lifted.");

        LiftedAt = liftedAt;
        LiftedByUserId = liftedByUserId;
        LiftNote = liftNote.Trim();
    }

    /// <summary>Whether it is biting on the given day.</summary>
    public bool IsInForceOn(DateOnly on) => !IsLifted && EffectiveFrom <= on;
}

/// <summary>The credential rules (spec §42; HIS-098), as pure functions.</summary>
public static class PharmacyCredentialRules
{
    /// <summary>
    /// How many days before expiry a licence starts warning. Long enough that renewal is possible
    /// and short enough that the warning still means something.
    /// </summary>
    public const int ExpiryWarningDays = 30;

    /// <summary>
    /// The credential that decides whether somebody may verify or dispense. A degree and a BLS card
    /// are real credentials and neither is the thing that makes dispensing lawful.
    /// </summary>
    public const CredentialCategory GatingCategory = CredentialCategory.ProfessionalLicense;

    /// <summary>
    /// Whether a credential in this state permits pharmacy work.
    ///
    /// <see cref="CredentialVerificationStatus.Expiring"/> does NOT block: it is a warning about a
    /// licence that is still valid, and blocking on it would stop a pharmacist working a month early.
    /// Draft and PendingVerification do block — an unverified licence is a claim, not a credential.
    /// </summary>
    public static bool Allows(CredentialVerificationStatus status) => status is
        CredentialVerificationStatus.Verified
        or CredentialVerificationStatus.Expiring;

    /// <summary>Whether the licence has run out by this date, whatever its recorded status says.</summary>
    public static bool HasExpired(DateOnly? expiryDate, DateOnly on) => expiryDate is { } expiry && expiry < on;

    /// <summary>Whether it is close enough to expiry to say so.</summary>
    public static bool IsExpiring(DateOnly? expiryDate, DateOnly on, int warningDays = ExpiryWarningDays) =>
        expiryDate is { } expiry && expiry >= on && expiry <= on.AddDays(warningDays);

    /// <summary>
    /// Whether the licence itself permits work on this day: the recorded status allows it and the
    /// date has not passed. Both, because a credential whose status nobody has updated since it
    /// expired is exactly the case this gate exists for.
    /// </summary>
    public static bool LicencePermits(CredentialVerificationStatus status, DateOnly? expiryDate, DateOnly on) =>
        Allows(status) && !HasExpired(expiryDate, on);

    /// <summary>
    /// The reason a licence in this state blocks, for the message the pharmacist reads. Null when it
    /// does not block.
    /// </summary>
    public static PharmacySuspensionReason? BlockingReason(
        CredentialVerificationStatus status, DateOnly? expiryDate, DateOnly on)
    {
        if (HasExpired(expiryDate, on) || status is CredentialVerificationStatus.Expired)
            return PharmacySuspensionReason.CredentialExpired;

        if (status is CredentialVerificationStatus.Suspended
            or CredentialVerificationStatus.Revoked
            or CredentialVerificationStatus.Rejected)
        {
            return PharmacySuspensionReason.CredentialWithdrawn;
        }

        return Allows(status) ? null : PharmacySuspensionReason.CredentialExpired;
    }
}
