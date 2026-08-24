using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A family member of an employee, eligible for dependent enrollment on a <see cref="BenefitEnrollment"/>
/// or <see cref="InsuranceEnrollment"/> (spec §61-62). No dependent/family-member entity existed anywhere
/// in this codebase before this phase (confirmed by search) -- this is the single shared record both
/// Benefits and Insurance enroll against, rather than each module inventing its own.
/// </summary>
public sealed class EmployeeDependent : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public string FullName { get; private set; } = null!;

    public DependentRelationship Relationship { get; private set; }

    public DateOnly? DateOfBirth { get; private set; }

    public string? NationalId { get; private set; }

    public bool IsActive { get; private set; }

    private EmployeeDependent()
    {
    }

    public static EmployeeDependent Create(Guid employeeId, string fullName, DependentRelationship relationship, DateOnly? dateOfBirth, string? nationalId)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (string.IsNullOrWhiteSpace(fullName))
            throw new ArgumentException("Dependent name is required.", nameof(fullName));

        return new EmployeeDependent
        {
            EmployeeId = employeeId,
            FullName = fullName.Trim(),
            Relationship = relationship,
            DateOfBirth = dateOfBirth,
            NationalId = string.IsNullOrWhiteSpace(nationalId) ? null : nationalId.Trim(),
            IsActive = true
        };
    }

    public void Update(string fullName, DependentRelationship relationship, DateOnly? dateOfBirth, string? nationalId)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            throw new ArgumentException("Dependent name is required.", nameof(fullName));

        FullName = fullName.Trim();
        Relationship = relationship;
        DateOfBirth = dateOfBirth;
        NationalId = string.IsNullOrWhiteSpace(nationalId) ? null : nationalId.Trim();
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
