using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// A clinical pharmacist's recommendation and what came of it (spec §32). The category, the outcome
/// and the severity are typed so acceptance rate and intervention mix are reportable; the
/// recommendation itself and the prescriber's answer stay narrative, because that is genuinely what
/// they are.
///
/// The spec is explicit that intervention reporting must not overstate financial savings unless the
/// methodology is defined, so there is deliberately no cost-avoidance field here.
/// </summary>
public sealed class ClinicalPharmacyIntervention : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid? EncounterId { get; private set; }

    /// <summary>The pharmacy order this was raised against, when it concerns a specific order.</summary>
    public Guid? PharmacyOrderId { get; private set; }

    /// <summary>The medication concerned. Null for a patient-level intervention such as reconciliation.</summary>
    public Guid? MedicationConceptId { get; private set; }

    public InterventionType InterventionType { get; private set; }

    public VerificationIssueSeverity Severity { get; private set; }

    /// <summary>What the pharmacist recommended, in their words.</summary>
    public string Recommendation { get; private set; } = null!;

    public Guid PharmacistUserId { get; private set; }

    public DateTimeOffset RaisedAt { get; private set; }

    /// <summary>The prescriber the recommendation was put to, where one applies.</summary>
    public Guid? PrescriberUserId { get; private set; }

    public InterventionOutcome Outcome { get; private set; }

    public string? PrescriberResponse { get; private set; }

    public DateTimeOffset? RespondedAt { get; private set; }

    public Guid? RespondedByUserId { get; private set; }

    /// <summary>Free clinical note; the reportable facts are the typed fields.</summary>
    public string? Notes { get; private set; }

    private ClinicalPharmacyIntervention()
    {
    }

    public static ClinicalPharmacyIntervention Create(
        Guid patientId,
        InterventionType interventionType,
        VerificationIssueSeverity severity,
        string recommendation,
        Guid pharmacistUserId,
        DateTimeOffset raisedAt,
        Guid? encounterId = null,
        Guid? pharmacyOrderId = null,
        Guid? medicationConceptId = null,
        Guid? prescriberUserId = null,
        string? notes = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(recommendation))
            throw new ArgumentException("A recommendation is required.", nameof(recommendation));

        if (pharmacistUserId == Guid.Empty)
            throw new ArgumentException("A pharmacist is required.", nameof(pharmacistUserId));

        return new ClinicalPharmacyIntervention
        {
            PatientId = patientId,
            EncounterId = encounterId,
            PharmacyOrderId = pharmacyOrderId,
            MedicationConceptId = medicationConceptId,
            InterventionType = interventionType,
            Severity = severity,
            Recommendation = recommendation.Trim(),
            PharmacistUserId = pharmacistUserId,
            RaisedAt = raisedAt,
            PrescriberUserId = prescriberUserId,
            // Pending, not Accepted: an unanswered recommendation is not an accepted one, and the
            // acceptance-rate report depends on the difference (spec §32).
            Outcome = InterventionOutcome.Pending,
            Notes = Trimmed(notes),
        };
    }

    /// <summary>Records the prescriber's answer. Only a pending intervention can be answered.</summary>
    public void RecordOutcome(
        InterventionOutcome outcome, string? response, Guid respondedByUserId, DateTimeOffset respondedAt)
    {
        if (Outcome is not InterventionOutcome.Pending)
            throw new InvalidOperationException($"An intervention already resolved as '{Outcome}' cannot be answered again.");

        if (outcome is InterventionOutcome.Pending)
            throw new ArgumentException("An outcome must resolve the intervention.", nameof(outcome));

        // A rejection that says nothing teaches the pharmacy nothing, and the spec asks for the
        // prescriber response to be part of the record (§32).
        if (outcome is InterventionOutcome.Rejected && string.IsNullOrWhiteSpace(response))
            throw new ArgumentException("A rejected recommendation requires the prescriber's reason.", nameof(response));

        Outcome = outcome;
        PrescriberResponse = Trimmed(response);
        RespondedByUserId = respondedByUserId;
        RespondedAt = respondedAt;
    }

    public void Withdraw(DateTimeOffset withdrawnAt, Guid withdrawnByUserId)
    {
        if (Outcome is not InterventionOutcome.Pending)
            throw new InvalidOperationException($"An intervention already resolved as '{Outcome}' cannot be withdrawn.");

        Outcome = InterventionOutcome.Withdrawn;
        RespondedByUserId = withdrawnByUserId;
        RespondedAt = withdrawnAt;
    }

    public void AmendNotes(string? notes) => Notes = Trimmed(notes);

    /// <summary>
    /// Counts toward the acceptance rate. A withdrawn or not-applicable intervention is excluded from
    /// both numerator and denominator -- it never reached a clinical decision (spec §32).
    /// </summary>
    public bool CountsTowardAcceptanceRate =>
        Outcome is InterventionOutcome.Accepted
            or InterventionOutcome.AcceptedWithModification
            or InterventionOutcome.Rejected;

    public bool WasAccepted =>
        Outcome is InterventionOutcome.Accepted or InterventionOutcome.AcceptedWithModification;

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
