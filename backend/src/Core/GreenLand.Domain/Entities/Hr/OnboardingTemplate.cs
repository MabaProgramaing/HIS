using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A configurable onboarding checklist definition, scoped by any combination of Job/Employee Type/
/// Org Unit/Facility (spec §18). All scope fields null means "applies to everyone" -- callers pick the
/// most specific matching template when starting onboarding for a new hire.
/// </summary>
public sealed class OnboardingTemplate : AuditableEntity
{
    public string Name { get; private set; } = null!;

    public string? Description { get; private set; }

    public Guid? JobId { get; private set; }

    public EmployeeType? EmployeeType { get; private set; }

    public Guid? OrgUnitId { get; private set; }

    public Guid? FacilityId { get; private set; }

    public bool IsActive { get; private set; }

    private OnboardingTemplate()
    {
    }

    public static OnboardingTemplate Create(
        string name, string? description, Guid? jobId, EmployeeType? employeeType, Guid? orgUnitId, Guid? facilityId)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));

        return new OnboardingTemplate
        {
            Name = name.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            JobId = jobId,
            EmployeeType = employeeType,
            OrgUnitId = orgUnitId,
            FacilityId = facilityId,
            IsActive = true
        };
    }

    public void Update(string name, string? description, Guid? jobId, EmployeeType? employeeType, Guid? orgUnitId, Guid? facilityId)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));

        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        JobId = jobId;
        EmployeeType = employeeType;
        OrgUnitId = orgUnitId;
        FacilityId = facilityId;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
