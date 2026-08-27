using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Safety-critical patient allergy/intolerance record. Never hard-deleted or silently rewritten
/// -- clinical details can be refined (unlike a signed ClinicalNote), but the status/history of
/// the record is always preserved (spec §20).
/// </summary>
public sealed class Allergy : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public AllergyCategory Category { get; private set; }

    /// <summary>Authoritative allergen reference (allergen catalog). The <see cref="Allergen"/> string is the display snapshot (policy §7); legacy rows predate the catalog and carry only the snapshot.</summary>
    public Guid? AllergenItemId { get; private set; }

    public string Allergen { get; private set; } = null!;

    /// <summary>Authoritative reaction reference (allergy-reaction catalog); <see cref="ReactionDescription"/> is the snapshot/narrative.</summary>
    public Guid? ReactionItemId { get; private set; }

    public string ReactionDescription { get; private set; } = null!;

    public AllergySeverity Severity { get; private set; }

    public AllergyCriticality Criticality { get; private set; }

    public AllergyVerificationStatus VerificationStatus { get; private set; }

    public AllergyStatus Status { get; private set; }

    public DateOnly? OnsetDate { get; private set; }

    public string? Notes { get; private set; }

    public Guid RecordedBy { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    private Allergy()
    {
    }

    public static Allergy Create(
        Guid patientId,
        AllergyCategory category,
        string allergen,
        string reactionDescription,
        AllergySeverity severity,
        AllergyCriticality criticality,
        AllergyVerificationStatus verificationStatus,
        Guid recordedBy,
        DateTimeOffset recordedAt,
        DateOnly? onsetDate = null,
        string? notes = null,
        Guid? allergenItemId = null,
        Guid? reactionItemId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(allergen))
            throw new ArgumentException("Allergen is required.", nameof(allergen));

        if (string.IsNullOrWhiteSpace(reactionDescription))
            throw new ArgumentException("Reaction description is required.", nameof(reactionDescription));

        if (recordedBy == Guid.Empty)
            throw new ArgumentException("Recorder is required.", nameof(recordedBy));

        var allergy = new Allergy
        {
            PatientId = patientId,
            Category = category,
            AllergenItemId = allergenItemId,
            Allergen = allergen.Trim(),
            ReactionItemId = reactionItemId,
            ReactionDescription = reactionDescription.Trim(),
            Severity = severity,
            Criticality = criticality,
            VerificationStatus = verificationStatus,
            Status = AllergyStatus.Active,
            OnsetDate = onsetDate,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            RecordedBy = recordedBy,
            RecordedAt = recordedAt,
        };

        allergy.AddDomainEvent(new AllergyRecordedDomainEvent(allergy.Id, allergy.PatientId, allergy.Allergen, allergy.Criticality));

        return allergy;
    }

    public void UpdateClinicalDetails(
        string reactionDescription, AllergySeverity severity, AllergyCriticality criticality, AllergyVerificationStatus verificationStatus, string? notes)
    {
        if (string.IsNullOrWhiteSpace(reactionDescription))
            throw new ArgumentException("Reaction description is required.", nameof(reactionDescription));

        ReactionDescription = reactionDescription.Trim();
        Severity = severity;
        Criticality = criticality;
        VerificationStatus = verificationStatus;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void ChangeStatus(AllergyStatus status)
    {
        var previousStatus = Status;
        Status = status;

        AddDomainEvent(new AllergyStatusChangedDomainEvent(Id, PatientId, previousStatus, status));
    }
}
