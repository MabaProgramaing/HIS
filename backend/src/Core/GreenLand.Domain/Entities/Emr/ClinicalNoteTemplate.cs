using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// The named template (e.g. "Cardiology SOAP Note") -- unlike AnatomicalStructure/Permission,
/// this is admin-creatable through the API, since templates genuinely vary per facility/specialty
/// in ways a fixed seed catalog can't anticipate (spec §24).
/// </summary>
public sealed class ClinicalNoteTemplate : AuditableEntity
{
    public string Name { get; private set; } = null!;

    public ClinicalNoteType NoteType { get; private set; }

    /// <summary>Coded specialty ("specialty" catalog, structured-data policy §1); <see cref="Specialty"/> keeps the text snapshot.</summary>
    public Guid? SpecialtyItemId { get; private set; }

    public string? Specialty { get; private set; }

    /// <summary>Coded department ("department" catalog); <see cref="Department"/> keeps the text snapshot.</summary>
    public Guid? DepartmentItemId { get; private set; }

    public string? Department { get; private set; }

    public bool RequiresCosignature { get; private set; }

    public bool IsActive { get; private set; }

    private ClinicalNoteTemplate()
    {
    }

    public static ClinicalNoteTemplate Create(
        string name, ClinicalNoteType noteType, bool requiresCosignature, string? specialty = null, string? department = null,
        Guid? specialtyItemId = null, Guid? departmentItemId = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Template name is required.", nameof(name));

        return new ClinicalNoteTemplate
        {
            Name = name.Trim(),
            NoteType = noteType,
            SpecialtyItemId = specialtyItemId,
            Specialty = string.IsNullOrWhiteSpace(specialty) ? null : specialty.Trim(),
            DepartmentItemId = departmentItemId,
            Department = string.IsNullOrWhiteSpace(department) ? null : department.Trim(),
            RequiresCosignature = requiresCosignature,
            IsActive = true,
        };
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
