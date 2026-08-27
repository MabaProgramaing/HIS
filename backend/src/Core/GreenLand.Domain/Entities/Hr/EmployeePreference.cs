using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One employee's scheduling preferences (spec §162) -- Preferred Shifts, Unavailable Dates, Preferred Days
/// Off (via the <see cref="EmployeePreferredShift"/>/<see cref="EmployeeUnavailablePeriod"/>/
/// <see cref="EmployeePreferredDayOff"/> child rows), and a preferred department captured directly here. The
/// spec is explicit that these are considered, never guaranteed, by whoever builds a roster -- there is no
/// approval workflow and nothing here feeds <c>RosterConflictDetector</c> automatically; a human roster
/// planner reads this data through the admin-facing read query instead. One row per employee: a resubmission
/// replaces the whole set rather than versioning it, the same "current settings, not a history ledger" shape
/// as <see cref="Employee"/>'s own contact-info fields.
/// </summary>
public sealed class EmployeePreference : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public Guid? PreferredOrgUnitId { get; private set; }

    private EmployeePreference()
    {
    }

    public static EmployeePreference Create(Guid employeeId, Guid? preferredOrgUnitId)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        return new EmployeePreference
        {
            EmployeeId = employeeId,
            PreferredOrgUnitId = preferredOrgUnitId
        };
    }

    public void SetPreferredOrgUnit(Guid? preferredOrgUnitId) => PreferredOrgUnitId = preferredOrgUnitId;
}
