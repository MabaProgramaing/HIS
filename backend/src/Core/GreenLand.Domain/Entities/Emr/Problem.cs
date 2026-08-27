using GreenLand.Domain.Common;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Longitudinal problem-list entry. Status transitions are recorded, never deleted or
/// overwritten — a resolved problem stays in the list with Status = Resolved (spec §18).
/// </summary>
public sealed class Problem : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid? EncounterId { get; private set; }

    public string Description { get; private set; } = null!;

    /// <summary>Authoritative diagnosis reference (DiagnosisDefinition, policy §12); <see cref="Code"/> keeps the terminology snapshot. Legacy rows predate the catalog.</summary>
    public Guid? DiagnosisDefinitionId { get; private set; }

    public ClinicalCode? Code { get; private set; }

    public ProblemStatus Status { get; private set; }

    public ProblemChronicity Chronicity { get; private set; }

    public ProblemCertainty Certainty { get; private set; }

    public DateOnly? OnsetDate { get; private set; }

    public DateOnly? ResolvedDate { get; private set; }

    public string? Notes { get; private set; }

    private Problem()
    {
    }

    public static Problem Create(
        Guid patientId,
        string description,
        ProblemChronicity chronicity,
        ProblemCertainty certainty,
        Guid? encounterId = null,
        ClinicalCode? code = null,
        DateOnly? onsetDate = null,
        string? notes = null,
        Guid? diagnosisDefinitionId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Problem description is required.", nameof(description));

        var problem = new Problem
        {
            PatientId = patientId,
            EncounterId = encounterId,
            Description = description.Trim(),
            DiagnosisDefinitionId = diagnosisDefinitionId,
            Code = code,
            Status = ProblemStatus.Active,
            Chronicity = chronicity,
            Certainty = certainty,
            OnsetDate = onsetDate,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };

        problem.AddDomainEvent(new ProblemAddedDomainEvent(problem.Id, problem.PatientId, problem.Description));

        return problem;
    }

    public void ChangeStatus(ProblemStatus status, DateOnly? resolvedDate = null)
    {
        if (status == ProblemStatus.Resolved && resolvedDate is null)
            throw new ArgumentException("A resolved date is required when marking a problem resolved.", nameof(resolvedDate));

        var previousStatus = Status;
        Status = status;
        ResolvedDate = status == ProblemStatus.Resolved ? resolvedDate : ResolvedDate;

        AddDomainEvent(new ProblemStatusChangedDomainEvent(Id, PatientId, previousStatus, status));
    }
}
