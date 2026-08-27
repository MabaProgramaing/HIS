using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>ED triage assessment (spec §44). Acuity 1 (resuscitation) to 5 (non-urgent).</summary>
public sealed class TriageAssessment : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid EncounterId { get; private set; }

    public int AcuityLevel { get; private set; }

    /// <summary>Coded presenting complaint ("symptom" catalog, policy §16); <see cref="PresentingComplaint"/> keeps the text snapshot.</summary>
    public Guid? PresentingComplaintItemId { get; private set; }

    public string PresentingComplaint { get; private set; } = null!;

    public int? PainScore { get; private set; }

    /// <summary>Coded consciousness level ("consciousness-level" catalog, policy §16); <see cref="ConsciousnessLevel"/> keeps the text snapshot.</summary>
    public Guid? ConsciousnessLevelItemId { get; private set; }

    public string? ConsciousnessLevel { get; private set; }

    public string? ImmediateRisks { get; private set; }

    public bool IsolationRequired { get; private set; }

    public string? IsolationReason { get; private set; }

    public Guid? VitalSignsId { get; private set; }

    public Guid TriagedBy { get; private set; }

    public DateTimeOffset TriagedAt { get; private set; }

    private TriageAssessment()
    {
    }

    public static TriageAssessment Create(
        Guid patientId,
        Guid encounterId,
        int acuityLevel,
        string presentingComplaint,
        Guid triagedBy,
        DateTimeOffset triagedAt,
        Guid? presentingComplaintItemId = null,
        int? painScore = null,
        Guid? consciousnessLevelItemId = null,
        string? consciousnessLevel = null,
        string? immediateRisks = null,
        bool isolationRequired = false,
        string? isolationReason = null,
        Guid? vitalSignsId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (encounterId == Guid.Empty)
            throw new ArgumentException("Encounter is required.", nameof(encounterId));

        if (acuityLevel is < 1 or > 5)
            throw new ArgumentException("Acuity level must be between 1 and 5.", nameof(acuityLevel));

        if (string.IsNullOrWhiteSpace(presentingComplaint))
            throw new ArgumentException("Presenting complaint is required.", nameof(presentingComplaint));

        if (triagedBy == Guid.Empty)
            throw new ArgumentException("The triaging nurse is required.", nameof(triagedBy));

        if (painScore is < 0 or > 10)
            throw new ArgumentException("Pain score must be between 0 and 10.", nameof(painScore));

        if (isolationRequired && string.IsNullOrWhiteSpace(isolationReason))
            throw new ArgumentException("An isolation reason is required when isolation is indicated.", nameof(isolationReason));

        var triage = new TriageAssessment
        {
            PatientId = patientId,
            EncounterId = encounterId,
            AcuityLevel = acuityLevel,
            PresentingComplaintItemId = presentingComplaintItemId,
            PresentingComplaint = presentingComplaint.Trim(),
            PainScore = painScore,
            ConsciousnessLevelItemId = consciousnessLevelItemId,
            ConsciousnessLevel = string.IsNullOrWhiteSpace(consciousnessLevel) ? null : consciousnessLevel.Trim(),
            ImmediateRisks = string.IsNullOrWhiteSpace(immediateRisks) ? null : immediateRisks.Trim(),
            IsolationRequired = isolationRequired,
            IsolationReason = string.IsNullOrWhiteSpace(isolationReason) ? null : isolationReason.Trim(),
            VitalSignsId = vitalSignsId,
            TriagedBy = triagedBy,
            TriagedAt = triagedAt,
        };

        triage.AddDomainEvent(new TriageRecordedDomainEvent(triage.Id, triage.PatientId, triage.AcuityLevel));

        return triage;
    }
}
