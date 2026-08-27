using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>Performed-procedure documentation (spec §38).</summary>
public sealed class ProcedureRecord : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid? EncounterId { get; private set; }

    public Guid? ClinicalOrderId { get; private set; }

    /// <summary>Authoritative procedure reference (ProcedureDefinition, policy §12); <see cref="ProcedureName"/> keeps the text snapshot.</summary>
    public Guid? ProcedureDefinitionId { get; private set; }

    public string ProcedureName { get; private set; } = null!;

    /// <summary>Coded indication (DiagnosisDefinition, policy §12); <see cref="Indication"/> keeps the text snapshot.</summary>
    public Guid? IndicationDiagnosisId { get; private set; }

    public string? Indication { get; private set; }

    public DateTimeOffset PerformedAt { get; private set; }

    public string? Location { get; private set; }

    public Guid ProviderId { get; private set; }

    public string? Assistants { get; private set; }

    public string? Findings { get; private set; }

    public string? Complications { get; private set; }

    public ProcedureOutcome? Outcome { get; private set; }

    public string? MaterialsUsed { get; private set; }

    public string? Notes { get; private set; }

    private ProcedureRecord()
    {
    }

    public static ProcedureRecord Create(
        Guid patientId,
        string procedureName,
        Guid providerId,
        DateTimeOffset performedAt,
        Guid? encounterId = null,
        Guid? clinicalOrderId = null,
        Guid? procedureDefinitionId = null,
        Guid? indicationDiagnosisId = null,
        string? indication = null,
        string? location = null,
        string? assistants = null,
        string? findings = null,
        string? complications = null,
        ProcedureOutcome? outcome = null,
        string? materialsUsed = null,
        string? notes = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(procedureName))
            throw new ArgumentException("Procedure name is required.", nameof(procedureName));

        if (providerId == Guid.Empty)
            throw new ArgumentException("Provider is required.", nameof(providerId));

        var record = new ProcedureRecord
        {
            PatientId = patientId,
            EncounterId = encounterId,
            ClinicalOrderId = clinicalOrderId,
            ProcedureDefinitionId = procedureDefinitionId,
            ProcedureName = procedureName.Trim(),
            IndicationDiagnosisId = indicationDiagnosisId,
            Indication = string.IsNullOrWhiteSpace(indication) ? null : indication.Trim(),
            PerformedAt = performedAt,
            Location = string.IsNullOrWhiteSpace(location) ? null : location.Trim(),
            ProviderId = providerId,
            Assistants = string.IsNullOrWhiteSpace(assistants) ? null : assistants.Trim(),
            Findings = string.IsNullOrWhiteSpace(findings) ? null : findings.Trim(),
            Complications = string.IsNullOrWhiteSpace(complications) ? null : complications.Trim(),
            Outcome = outcome,
            MaterialsUsed = string.IsNullOrWhiteSpace(materialsUsed) ? null : materialsUsed.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };

        record.AddDomainEvent(new ProcedureRecordedDomainEvent(record.Id, record.PatientId, record.ProcedureName));

        return record;
    }
}
