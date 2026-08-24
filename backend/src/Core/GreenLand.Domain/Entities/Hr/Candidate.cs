using GreenLand.Domain.Common;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A person in the applicant tracking system (spec §12) -- either applying against a specific
/// requisition or sitting in the general candidate/talent pool for future openings. Skills, licenses,
/// and certifications are kept as free-text summaries for now rather than links to the Competency/
/// Credential catalogs (spec §21, §30), which don't exist yet.
/// </summary>
public sealed class Candidate : AuditableEntity
{
    public string CandidateNumber { get; private set; } = null!;

    public PersonName Name { get; private set; } = null!;

    public string Email { get; private set; } = null!;

    public string? Phone { get; private set; }

    public DateOnly? DateOfBirth { get; private set; }

    public Gender? Gender { get; private set; }

    public string? Nationality { get; private set; }

    public string? NationalId { get; private set; }

    public string? PassportNumber { get; private set; }

    public string? CurrentEmployer { get; private set; }

    public string? CurrentJobTitle { get; private set; }

    public decimal? CurrentSalary { get; private set; }

    public decimal? ExpectedSalary { get; private set; }

    public int? NoticePeriodDays { get; private set; }

    public DateOnly? AvailabilityDate { get; private set; }

    public string? Specialty { get; private set; }

    public string? SkillsSummary { get; private set; }

    public string? LicensesSummary { get; private set; }

    public string? CertificationsSummary { get; private set; }

    public RecruitmentSource RecruitmentSource { get; private set; }

    public Guid? ReferredByEmployeeId { get; private set; }

    public string? Notes { get; private set; }

    public bool IsBlacklisted { get; private set; }

    public string? BlacklistReason { get; private set; }

    public DateTimeOffset? ConsentGivenAt { get; private set; }

    public bool IsActive { get; private set; }

    private Candidate()
    {
    }

    public static Candidate Create(
        string candidateNumber,
        PersonName name,
        string email,
        string? phone,
        DateOnly? dateOfBirth,
        Gender? gender,
        string? nationality,
        string? nationalId,
        string? passportNumber,
        string? currentEmployer,
        string? currentJobTitle,
        decimal? currentSalary,
        decimal? expectedSalary,
        int? noticePeriodDays,
        DateOnly? availabilityDate,
        string? specialty,
        string? skillsSummary,
        string? licensesSummary,
        string? certificationsSummary,
        RecruitmentSource recruitmentSource,
        Guid? referredByEmployeeId,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(candidateNumber))
            throw new ArgumentException("Candidate number is required.", nameof(candidateNumber));

        ArgumentNullException.ThrowIfNull(name);

        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email is required.", nameof(email));

        if (recruitmentSource == RecruitmentSource.Referral && referredByEmployeeId is null)
            throw new ArgumentException("A referral source requires the referring employee.", nameof(referredByEmployeeId));

        return new Candidate
        {
            CandidateNumber = candidateNumber.Trim().ToUpperInvariant(),
            Name = name,
            Email = email.Trim().ToLowerInvariant(),
            Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim(),
            DateOfBirth = dateOfBirth,
            Gender = gender,
            Nationality = string.IsNullOrWhiteSpace(nationality) ? null : nationality.Trim(),
            NationalId = string.IsNullOrWhiteSpace(nationalId) ? null : nationalId.Trim(),
            PassportNumber = string.IsNullOrWhiteSpace(passportNumber) ? null : passportNumber.Trim(),
            CurrentEmployer = string.IsNullOrWhiteSpace(currentEmployer) ? null : currentEmployer.Trim(),
            CurrentJobTitle = string.IsNullOrWhiteSpace(currentJobTitle) ? null : currentJobTitle.Trim(),
            CurrentSalary = currentSalary,
            ExpectedSalary = expectedSalary,
            NoticePeriodDays = noticePeriodDays,
            AvailabilityDate = availabilityDate,
            Specialty = string.IsNullOrWhiteSpace(specialty) ? null : specialty.Trim(),
            SkillsSummary = string.IsNullOrWhiteSpace(skillsSummary) ? null : skillsSummary.Trim(),
            LicensesSummary = string.IsNullOrWhiteSpace(licensesSummary) ? null : licensesSummary.Trim(),
            CertificationsSummary = string.IsNullOrWhiteSpace(certificationsSummary) ? null : certificationsSummary.Trim(),
            RecruitmentSource = recruitmentSource,
            ReferredByEmployeeId = recruitmentSource == RecruitmentSource.Referral ? referredByEmployeeId : null,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            IsBlacklisted = false,
            IsActive = true
        };
    }

    public void UpdateProfile(
        PersonName name,
        string email,
        string? phone,
        DateOnly? dateOfBirth,
        Gender? gender,
        string? nationality,
        string? nationalId,
        string? passportNumber,
        string? currentEmployer,
        string? currentJobTitle,
        decimal? currentSalary,
        decimal? expectedSalary,
        int? noticePeriodDays,
        DateOnly? availabilityDate,
        string? specialty,
        string? skillsSummary,
        string? licensesSummary,
        string? certificationsSummary,
        string? notes)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email is required.", nameof(email));

        Name = name;
        Email = email.Trim().ToLowerInvariant();
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        DateOfBirth = dateOfBirth;
        Gender = gender;
        Nationality = string.IsNullOrWhiteSpace(nationality) ? null : nationality.Trim();
        NationalId = string.IsNullOrWhiteSpace(nationalId) ? null : nationalId.Trim();
        PassportNumber = string.IsNullOrWhiteSpace(passportNumber) ? null : passportNumber.Trim();
        CurrentEmployer = string.IsNullOrWhiteSpace(currentEmployer) ? null : currentEmployer.Trim();
        CurrentJobTitle = string.IsNullOrWhiteSpace(currentJobTitle) ? null : currentJobTitle.Trim();
        CurrentSalary = currentSalary;
        ExpectedSalary = expectedSalary;
        NoticePeriodDays = noticePeriodDays;
        AvailabilityDate = availabilityDate;
        Specialty = string.IsNullOrWhiteSpace(specialty) ? null : specialty.Trim();
        SkillsSummary = string.IsNullOrWhiteSpace(skillsSummary) ? null : skillsSummary.Trim();
        LicensesSummary = string.IsNullOrWhiteSpace(licensesSummary) ? null : licensesSummary.Trim();
        CertificationsSummary = string.IsNullOrWhiteSpace(certificationsSummary) ? null : certificationsSummary.Trim();
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void SetBlacklisted(bool blacklisted, string? reason)
    {
        IsBlacklisted = blacklisted;
        BlacklistReason = blacklisted && !string.IsNullOrWhiteSpace(reason) ? reason.Trim() : null;
    }

    public void RecordConsent(DateTimeOffset consentGivenAt) => ConsentGivenAt = consentGivenAt;

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
