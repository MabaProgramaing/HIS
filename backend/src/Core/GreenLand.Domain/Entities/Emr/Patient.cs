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

    public string? PassportNumber { get; private set; }

    /// <summary>Free-form external identifiers (payer/insurer/legacy MRNs), "system:value" pairs separated by ";".</summary>
    public string? ExternalIdentifiers { get; private set; }

    public string? ArabicName { get; private set; }

    /// <summary>Coded values (policy §16) with text snapshots; catalogs: marital-status / nationality / language / occupation / city.</summary>
    public Guid? MaritalStatusItemId { get; private set; }

    public string? MaritalStatus { get; private set; }

    public Guid? NationalityItemId { get; private set; }

    public string? Nationality { get; private set; }

    public Guid? PreferredLanguageItemId { get; private set; }

    public string? PreferredLanguage { get; private set; }

    public Guid? OccupationItemId { get; private set; }

    public string? Occupation { get; private set; }

    public Guid? CityItemId { get; private set; }

    public string? SecondaryPhoneNumber { get; private set; }

    public string? Country { get; private set; }

    public string? EmergencyContactName { get; private set; }

    public Guid? EmergencyContactRelationItemId { get; private set; }

    public string? EmergencyContactRelation { get; private set; }

    public string? EmergencyContactPhone { get; private set; }

    public string? GuardianName { get; private set; }

    public Guid? GuardianRelationItemId { get; private set; }

    public string? GuardianRelation { get; private set; }

    public string? GuardianPhone { get; private set; }

    public string? GuardianAuthorizationInfo { get; private set; }

    public bool IsDeceased { get; private set; }

    public DateTimeOffset? DeceasedAt { get; private set; }

    public bool IsVip { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>Set when this record was physically merged into another chart (spec §3). The record survives -- history is never destroyed -- but everything clinical now lives on the target.</summary>
    public Guid? MergedIntoPatientId { get; private set; }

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
        string? nationalId,
        DateOnly? dateOfBirth = null)
    {
        ArgumentNullException.ThrowIfNull(name);

        Name = name;
        if (dateOfBirth.HasValue)
            DateOfBirth = dateOfBirth.Value;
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

    /// <summary>Spec §2 extended identification/demographics — separate from UpdateDemographics so the registration form and the extended form stay independent.</summary>
    public void UpdateExtendedDemographics(
        string? passportNumber,
        string? externalIdentifiers,
        string? arabicName,
        Guid? maritalStatusItemId,
        string? maritalStatus,
        Guid? nationalityItemId,
        string? nationality,
        Guid? preferredLanguageItemId,
        string? preferredLanguage,
        Guid? occupationItemId,
        string? occupation,
        Guid? cityItemId,
        string? secondaryPhoneNumber,
        string? country)
    {
        PassportNumber = Clean(passportNumber);
        ExternalIdentifiers = Clean(externalIdentifiers);
        ArabicName = Clean(arabicName);
        MaritalStatusItemId = maritalStatusItemId;
        MaritalStatus = Clean(maritalStatus);
        NationalityItemId = nationalityItemId;
        Nationality = Clean(nationality);
        PreferredLanguageItemId = preferredLanguageItemId;
        PreferredLanguage = Clean(preferredLanguage);
        OccupationItemId = occupationItemId;
        Occupation = Clean(occupation);
        CityItemId = cityItemId;
        SecondaryPhoneNumber = Clean(secondaryPhoneNumber);
        Country = Clean(country);

        AddDomainEvent(new PatientDemographicsUpdatedDomainEvent(Id));
    }

    public void SetEmergencyContact(string? name, Guid? relationItemId, string? relation, string? phone)
    {
        EmergencyContactName = Clean(name);
        EmergencyContactRelationItemId = relationItemId;
        EmergencyContactRelation = Clean(relation);
        EmergencyContactPhone = Clean(phone);
    }

    public void SetGuardian(string? name, Guid? relationItemId, string? relation, string? phone, string? authorizationInfo)
    {
        GuardianName = Clean(name);
        GuardianRelationItemId = relationItemId;
        GuardianRelation = Clean(relation);
        GuardianPhone = Clean(phone);
        GuardianAuthorizationInfo = Clean(authorizationInfo);
    }

    public void MarkDeceased(DateTimeOffset deceasedAt)
    {
        if (IsDeceased)
            throw new InvalidOperationException("This patient is already marked deceased.");

        IsDeceased = true;
        DeceasedAt = deceasedAt;
        IsActive = false;
    }

    public void SetVip(bool isVip) => IsVip = isVip;

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public void Deactivate() => IsActive = false;

    /// <summary>One-way: a merged chart never un-merges; correcting a wrong merge is a new merge back.</summary>
    public void MarkMergedInto(Guid targetPatientId)
    {
        if (targetPatientId == Guid.Empty || targetPatientId == Id)
            throw new ArgumentException("A patient cannot be merged into itself.", nameof(targetPatientId));

        if (MergedIntoPatientId is not null)
            throw new InvalidOperationException("This record has already been merged.");

        MergedIntoPatientId = targetPatientId;
        IsActive = false;
    }

    public void Activate() => IsActive = true;

    public void ClassifyConfidentiality(PatientConfidentialityLevel level)
    {
        if (level == ConfidentialityLevel)
            return;

        ConfidentialityLevel = level;

        AddDomainEvent(new PatientConfidentialityChangedDomainEvent(Id, level));
    }
}
