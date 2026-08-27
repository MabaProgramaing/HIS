using GreenLand.Domain.Common;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Demographics only — deliberately holds no clinical child collections (no Problems/Diagnoses
/// navigation). Every clinical record references PatientId directly and is queried
/// independently, so opening a chart never cascades into loading years of history at once
/// (spec §98). Patient merge/unmerge is out of scope here — see PHASE_1_BLUEPRINT.md §2.
/// </summary>
public sealed class Patient : AuditableEntity
{
    public string Mrn { get; private set; } = null!;

    public PersonName Name { get; private set; } = null!;

    public DateOnly DateOfBirth { get; private set; }

    public BiologicalSex BiologicalSex { get; private set; }

    public string? Gender { get; private set; }

    public BloodType BloodType { get; private set; }

    public string? PhoneNumber { get; private set; }

    public string? Email { get; private set; }

    public string? AddressLine { get; private set; }

    public string? City { get; private set; }

    public string? NationalId { get; private set; }

    public bool IsActive { get; private set; }

    public PatientConfidentialityLevel ConfidentialityLevel { get; private set; }

    private Patient()
    {
    }

    /// <summary>
    /// MRN is derived from the entity's own time-ordered Guid v7 Id rather than a DB sequence or
    /// caller input — no extra persistence infrastructure needed (see PHASE_1_BLUEPRINT.md §2).
    /// Uses the trailing hex characters, not the leading ones: a Guid v7's first 48 bits are a
    /// millisecond timestamp, so two patients registered in the same instant would collide if the
    /// MRN were sliced from the front. The tail carries the random/counter bits instead. Swappable
    /// later behind this factory method if the organization needs externally-assigned MRNs.
    /// </summary>
    public static Patient Create(
        PersonName name,
        DateOnly dateOfBirth,
        BiologicalSex biologicalSex,
        string? gender = null,
        BloodType bloodType = BloodType.Unknown,
        string? phoneNumber = null,
        string? email = null,
        string? addressLine = null,
        string? city = null,
        string? nationalId = null,
        PatientConfidentialityLevel confidentialityLevel = PatientConfidentialityLevel.Normal)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (dateOfBirth > DateOnly.FromDateTime(DateTime.UtcNow.Date))
            throw new ArgumentException("Date of birth cannot be in the future.", nameof(dateOfBirth));

        var patient = new Patient
        {
            Name = name,
            DateOfBirth = dateOfBirth,
            BiologicalSex = biologicalSex,
            Gender = string.IsNullOrWhiteSpace(gender) ? null : gender.Trim(),
            BloodType = bloodType,
            PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim(),
            Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant(),
            AddressLine = string.IsNullOrWhiteSpace(addressLine) ? null : addressLine.Trim(),
            City = string.IsNullOrWhiteSpace(city) ? null : city.Trim(),
            NationalId = string.IsNullOrWhiteSpace(nationalId) ? null : nationalId.Trim(),
            IsActive = true,
            ConfidentialityLevel = confidentialityLevel,
        };

        patient.Mrn = $"MRN-{patient.Id.ToString("N")[^12..].ToUpperInvariant()}";

        patient.AddDomainEvent(new PatientCreatedDomainEvent(patient.Id));

        return patient;
    }

    public void UpdateDemographics(
        PersonName name,
        BiologicalSex biologicalSex,
        string? gender,
        BloodType bloodType,
        string? phoneNumber,
        string? email,
        string? addressLine,
        string? city,
        string? nationalId)
    {
        ArgumentNullException.ThrowIfNull(name);

        Name = name;
        BiologicalSex = biologicalSex;
        Gender = string.IsNullOrWhiteSpace(gender) ? null : gender.Trim();
        BloodType = bloodType;
        PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
        AddressLine = string.IsNullOrWhiteSpace(addressLine) ? null : addressLine.Trim();
        City = string.IsNullOrWhiteSpace(city) ? null : city.Trim();
        NationalId = string.IsNullOrWhiteSpace(nationalId) ? null : nationalId.Trim();

        AddDomainEvent(new PatientDemographicsUpdatedDomainEvent(Id));
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    public void ClassifyConfidentiality(PatientConfidentialityLevel level)
    {
        if (level == ConfidentialityLevel)
            return;

        ConfidentialityLevel = level;

        AddDomainEvent(new PatientConfidentialityChangedDomainEvent(Id, level));
    }
}
