using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>Clinical consent record (spec §55). Withdrawal never deletes — the record flips to Withdrawn with a timestamp.</summary>
public sealed class PatientConsent : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid? EncounterId { get; private set; }

    /// <summary>Coded consent type ("consent-type" catalog, policy §16); <see cref="ConsentTypeName"/> keeps the text snapshot.</summary>
    public Guid? ConsentTypeItemId { get; private set; }

    public string ConsentTypeName { get; private set; } = null!;

    public ConsentGivenBy GivenBy { get; private set; }

    public string? GuardianName { get; private set; }

    public DateTimeOffset ConsentedAt { get; private set; }

    public int Version { get; private set; }

    public Guid ProviderId { get; private set; }

    public string? WitnessName { get; private set; }

    public string? SignatureReference { get; private set; }

    public ConsentStatus Status { get; private set; }

    public DateTimeOffset? WithdrawnAt { get; private set; }

    public string? Notes { get; private set; }

    private PatientConsent()
    {
    }

    public static PatientConsent Create(
        Guid patientId,
        string consentTypeName,
        ConsentGivenBy givenBy,
        Guid providerId,
        DateTimeOffset consentedAt,
        Guid? consentTypeItemId = null,
        Guid? encounterId = null,
        string? guardianName = null,
        int version = 1,
        string? witnessName = null,
        string? signatureReference = null,
        string? notes = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(consentTypeName))
            throw new ArgumentException("Consent type is required.", nameof(consentTypeName));

        if (providerId == Guid.Empty)
            throw new ArgumentException("Provider is required.", nameof(providerId));

        if (givenBy == ConsentGivenBy.Guardian && string.IsNullOrWhiteSpace(guardianName))
            throw new ArgumentException("Guardian name is required when a guardian consents.", nameof(guardianName));

        if (version < 1)
            throw new ArgumentException("Version must be positive.", nameof(version));

        return new PatientConsent
        {
            PatientId = patientId,
            EncounterId = encounterId,
            ConsentTypeItemId = consentTypeItemId,
            ConsentTypeName = consentTypeName.Trim(),
            GivenBy = givenBy,
            GuardianName = string.IsNullOrWhiteSpace(guardianName) ? null : guardianName.Trim(),
            ConsentedAt = consentedAt,
            Version = version,
            ProviderId = providerId,
            WitnessName = string.IsNullOrWhiteSpace(witnessName) ? null : witnessName.Trim(),
            SignatureReference = string.IsNullOrWhiteSpace(signatureReference) ? null : signatureReference.Trim(),
            Status = ConsentStatus.Active,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    public void Withdraw(DateTimeOffset withdrawnAt)
    {
        if (Status == ConsentStatus.Withdrawn)
            throw new InvalidOperationException("This consent is already withdrawn.");

        Status = ConsentStatus.Withdrawn;
        WithdrawnAt = withdrawnAt;
    }
}
