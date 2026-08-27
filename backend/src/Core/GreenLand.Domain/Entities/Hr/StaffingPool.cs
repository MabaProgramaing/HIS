using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A float/staffing pool (spec §163) -- e.g. "Nursing Float Pool" -- a named group of employees who can be
/// assigned across whichever departments the pool is configured as eligible for
/// (<see cref="StaffingPoolEligibleDepartment"/>), subject to each member's own Qualifications/Competency/
/// Credentials/Availability. Membership is recorded via <see cref="StaffingPoolMember"/>.
/// </summary>
public sealed class StaffingPool : AuditableEntity
{
    public string Name { get; private set; } = null!;

    public string? Description { get; private set; }

    public bool IsActive { get; private set; }

    private StaffingPool()
    {
    }

    public static StaffingPool Create(string name, string? description)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Staffing pool name is required.", nameof(name));

        return new StaffingPool
        {
            Name = name.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            IsActive = true
        };
    }

    public void UpdateDetails(string name, string? description)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Staffing pool name is required.", nameof(name));

        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
