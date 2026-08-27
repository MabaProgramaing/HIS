using GreenLand.Domain.Common;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Domain.Entities.Emr;

public sealed class FamilyHistoryEntry : AuditableEntity
{
    public Guid PatientId { get; private set; }

    /// <summary>Coded relationship ("relationship" catalog, policy §16); <see cref="Relationship"/> keeps the text snapshot.</summary>
    public Guid? RelationshipItemId { get; private set; }

    public string Relationship { get; private set; } = null!;

    public string Condition { get; private set; } = null!;

    /// <summary>Authoritative diagnosis reference (DiagnosisDefinition, policy §12); <see cref="Code"/> keeps the terminology snapshot. Legacy rows predate the catalog.</summary>
    public Guid? DiagnosisDefinitionId { get; private set; }

    public ClinicalCode? Code { get; private set; }

    public int? AgeOfOnset { get; private set; }

    public string? Notes { get; private set; }

    private FamilyHistoryEntry()
    {
    }

    public static FamilyHistoryEntry Create(
        Guid patientId, string relationship, string condition, ClinicalCode? code = null, int? ageOfOnset = null, string? notes = null,
        Guid? relationshipItemId = null, Guid? diagnosisDefinitionId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(relationship))
            throw new ArgumentException("Relationship is required.", nameof(relationship));

        if (string.IsNullOrWhiteSpace(condition))
            throw new ArgumentException("Condition is required.", nameof(condition));

        if (ageOfOnset is < 0)
            throw new ArgumentException("Age of onset cannot be negative.", nameof(ageOfOnset));

        var entry = new FamilyHistoryEntry
        {
            PatientId = patientId,
            RelationshipItemId = relationshipItemId,
            Relationship = relationship.Trim(),
            Condition = condition.Trim(),
            DiagnosisDefinitionId = diagnosisDefinitionId,
            Code = code,
            AgeOfOnset = ageOfOnset,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };

        entry.AddDomainEvent(new FamilyHistoryEntryAddedDomainEvent(entry.Id, entry.PatientId, entry.Condition));

        return entry;
    }
}
