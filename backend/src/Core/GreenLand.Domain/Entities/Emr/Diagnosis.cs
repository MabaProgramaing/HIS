using GreenLand.Domain.Common;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>Always encounter-scoped, unlike Problem — spec §19 diagnosis types are inherently tied to a clinical encounter.</summary>
public sealed class Diagnosis : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid EncounterId { get; private set; }

    public Guid? ProblemId { get; private set; }

    /// <summary>Authoritative diagnosis reference (DiagnosisDefinition, policy §12); <see cref="Code"/> keeps the terminology snapshot. Legacy rows predate the catalog.</summary>
    public Guid? DiagnosisDefinitionId { get; private set; }

    public ClinicalCode Code { get; private set; } = null!;

    public string ClinicalText { get; private set; } = null!;

    public DiagnosisType DiagnosisType { get; private set; }

    public DiagnosisStatus Status { get; private set; }

    public Guid? ProviderId { get; private set; }

    public DateTimeOffset DiagnosedAt { get; private set; }

    private Diagnosis()
    {
    }

    public static Diagnosis Create(
        Guid patientId,
        Guid encounterId,
        ClinicalCode code,
        string clinicalText,
        DiagnosisType diagnosisType,
        DateTimeOffset diagnosedAt,
        Guid? problemId = null,
        Guid? providerId = null,
        Guid? diagnosisDefinitionId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (encounterId == Guid.Empty)
            throw new ArgumentException("Encounter is required.", nameof(encounterId));

        ArgumentNullException.ThrowIfNull(code);

        if (string.IsNullOrWhiteSpace(clinicalText))
            throw new ArgumentException("Clinical text is required.", nameof(clinicalText));

        var diagnosis = new Diagnosis
        {
            PatientId = patientId,
            EncounterId = encounterId,
            ProblemId = problemId,
            DiagnosisDefinitionId = diagnosisDefinitionId,
            Code = code,
            ClinicalText = clinicalText.Trim(),
            DiagnosisType = diagnosisType,
            Status = DiagnosisStatus.Active,
            ProviderId = providerId,
            DiagnosedAt = diagnosedAt,
        };

        diagnosis.AddDomainEvent(new DiagnosisAddedDomainEvent(
            diagnosis.Id, diagnosis.PatientId, diagnosis.EncounterId, diagnosis.Code.Display, diagnosis.DiagnosisType));

        return diagnosis;
    }

    public void ChangeStatus(DiagnosisStatus status)
    {
        var previousStatus = Status;
        Status = status;

        AddDomainEvent(new DiagnosisStatusChangedDomainEvent(Id, PatientId, EncounterId, previousStatus, status));
    }
}
