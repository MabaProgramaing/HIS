using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One catalog entry (spec §70) -- e.g. "BLS Certification" (spec §71's healthcare-mandatory examples).
/// <see cref="IsMandatory"/> plus the four scope fields is the same "all null = applies to everyone,
/// most-specific-match wins" convention <see cref="LeavePolicy"/>/<see cref="PayrollComponent"/> already
/// use, narrowed to spec §71's own scoping list (Position/Job/Department/Facility) -- Specialty is
/// deliberately not a fifth field, the same call <see cref="PositionCompetency"/> already made for the
/// identical spec ask in §30 (Position is where Job/OrgUnit/Facility already converge in this build).
/// <see cref="ValidityMonths"/> null means a one-time, non-expiring requirement; set, it makes this course
/// a recurring requirement exactly like <see cref="Credential.ExpiryDate"/> -- see
/// <c>GetExpiringMandatoryTrainingsQuery</c>/<c>GetTrainingComplianceMatrixQuery</c> (spec §71/§73), the
/// training-side analogue of Phase 4's Credential Expiry Engine.
/// </summary>
public sealed class TrainingCourse : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public TrainingCategory Category { get; private set; }

    public string? Description { get; private set; }

    public decimal? DurationHours { get; private set; }

    public bool IsMandatory { get; private set; }

    public int? ValidityMonths { get; private set; }

    public Guid? PositionId { get; private set; }

    public Guid? JobId { get; private set; }

    public Guid? OrgUnitId { get; private set; }

    public Guid? FacilityId { get; private set; }

    public bool IsActive { get; private set; }

    private TrainingCourse()
    {
    }

    public static TrainingCourse Create(
        string code, string name, TrainingCategory category, string? description, decimal? durationHours,
        bool isMandatory, int? validityMonths, Guid? positionId, Guid? jobId, Guid? orgUnitId, Guid? facilityId)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Course code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Course name is required.", nameof(name));

        if (durationHours is < 0)
            throw new ArgumentException("Duration cannot be negative.", nameof(durationHours));

        if (validityMonths is <= 0)
            throw new ArgumentException("Validity months must be greater than 0 when set.", nameof(validityMonths));

        return new TrainingCourse
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Category = category,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            DurationHours = durationHours,
            IsMandatory = isMandatory,
            ValidityMonths = validityMonths,
            PositionId = positionId,
            JobId = jobId,
            OrgUnitId = orgUnitId,
            FacilityId = facilityId,
            IsActive = true
        };
    }

    public void Update(
        string name, TrainingCategory category, string? description, decimal? durationHours, bool isMandatory,
        int? validityMonths, Guid? positionId, Guid? jobId, Guid? orgUnitId, Guid? facilityId)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Course name is required.", nameof(name));

        if (durationHours is < 0)
            throw new ArgumentException("Duration cannot be negative.", nameof(durationHours));

        if (validityMonths is <= 0)
            throw new ArgumentException("Validity months must be greater than 0 when set.", nameof(validityMonths));

        Name = name.Trim();
        Category = category;
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        DurationHours = durationHours;
        IsMandatory = isMandatory;
        ValidityMonths = validityMonths;
        PositionId = positionId;
        JobId = jobId;
        OrgUnitId = orgUnitId;
        FacilityId = facilityId;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
