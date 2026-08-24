using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// The versioned, immutable field schema for a template -- once published, a version's
/// FieldDefinitionsJson never changes, so historical notes keep referencing exactly the schema
/// they were authored under (spec §24).
/// </summary>
public sealed class ClinicalNoteTemplateVersion : AuditableEntity
{
    public Guid ClinicalNoteTemplateId { get; private set; }

    public int VersionNumber { get; private set; }

    public string FieldDefinitionsJson { get; private set; } = null!;

    public DateTimeOffset PublishedAt { get; private set; }

    public bool IsActive { get; private set; }

    private ClinicalNoteTemplateVersion()
    {
    }

    public static ClinicalNoteTemplateVersion Create(
        Guid clinicalNoteTemplateId, int versionNumber, string fieldDefinitionsJson, DateTimeOffset publishedAt)
    {
        if (clinicalNoteTemplateId == Guid.Empty)
            throw new ArgumentException("Template is required.", nameof(clinicalNoteTemplateId));

        if (versionNumber < 1)
            throw new ArgumentException("Version number must be at least 1.", nameof(versionNumber));

        if (string.IsNullOrWhiteSpace(fieldDefinitionsJson))
            throw new ArgumentException("Field definitions are required.", nameof(fieldDefinitionsJson));

        return new ClinicalNoteTemplateVersion
        {
            ClinicalNoteTemplateId = clinicalNoteTemplateId,
            VersionNumber = versionNumber,
            FieldDefinitionsJson = fieldDefinitionsJson,
            PublishedAt = publishedAt,
            IsActive = true,
        };
    }

    /// <summary>Deactivated only for *new* notes when a newer version publishes -- never affects notes that already reference this version.</summary>
    public void Supersede() => IsActive = false;
}
