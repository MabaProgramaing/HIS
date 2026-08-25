using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One administered vaccine dose (spec §83). <see cref="VaccineName"/> is a free-text field rather than a
/// fixed catalog enum -- the spec itself says required vaccinations "depend on local policy" (its own
/// example list, Hepatitis B/Influenza/MMR/Varicella, is explicitly non-exhaustive), so a closed enum would
/// misrepresent that. Each dose is its own row (no versioning/superseding, unlike <see cref="Credential"/>)
/// since a second dose is a genuinely new event, not a correction of the first. Evidence (spec's own
/// "Evidence" field) attaches through the existing <see cref="EmployeeDocument"/> table
/// (DocumentType.VaccinationRecord, already present before this phase) rather than a new mechanism.
/// <see cref="BoosterDueDate"/> is this entity's analog of <see cref="Credential.ExpiryDate"/> -- tracked
/// by the real <c>GetExpiringVaccinationsQuery</c> engine, the same pattern as credential expiry.
/// </summary>
public sealed class VaccinationRecord : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public string VaccineName { get; private set; } = null!;

    public int DoseNumber { get; private set; }

    public DateOnly DateAdministered { get; private set; }

    public string? AdministeredBy { get; private set; }

    public string? BatchLotNumber { get; private set; }

    public string? TiterResult { get; private set; }

    public ImmunityStatus? ImmunityStatus { get; private set; }

    public DateOnly? BoosterDueDate { get; private set; }

    public string? Notes { get; private set; }

    private VaccinationRecord()
    {
    }

    public static VaccinationRecord Create(
        Guid employeeId, string vaccineName, int doseNumber, DateOnly dateAdministered, string? administeredBy,
        string? batchLotNumber, DateOnly? boosterDueDate, string? notes)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (string.IsNullOrWhiteSpace(vaccineName))
            throw new ArgumentException("Vaccine name is required.", nameof(vaccineName));

        if (doseNumber < 1)
            throw new ArgumentException("Dose number must be at least 1.", nameof(doseNumber));

        if (boosterDueDate is not null && boosterDueDate < dateAdministered)
            throw new ArgumentException("Booster due date cannot be before the date administered.", nameof(boosterDueDate));

        return new VaccinationRecord
        {
            EmployeeId = employeeId,
            VaccineName = vaccineName.Trim(),
            DoseNumber = doseNumber,
            DateAdministered = dateAdministered,
            AdministeredBy = string.IsNullOrWhiteSpace(administeredBy) ? null : administeredBy.Trim(),
            BatchLotNumber = string.IsNullOrWhiteSpace(batchLotNumber) ? null : batchLotNumber.Trim(),
            BoosterDueDate = boosterDueDate,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
        };
    }

    public void RecordTiterResult(string titerResult, ImmunityStatus immunityStatus)
    {
        if (TiterResult is not null)
            throw new InvalidOperationException("A titer result has already been recorded for this dose.");

        if (string.IsNullOrWhiteSpace(titerResult))
            throw new ArgumentException("Titer result is required.", nameof(titerResult));

        TiterResult = titerResult.Trim();
        ImmunityStatus = immunityStatus;
    }
}
