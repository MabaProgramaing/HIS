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

    /// <summary>
    /// When the employee last sent this set in. Its own field rather than the inherited
    /// <c>UpdatedAt</c>, which cannot answer the question: a resubmission replaces the child rows
    /// and usually leaves this row untouched, so EF never marks it modified and the audit stamp
    /// stays null however many times someone submits. That left "never submitted" and "submitted
    /// with no constraints" indistinguishable -- and telling the difference is the whole point of
    /// a planner opening the list before building a roster.
    /// </summary>
    public DateTimeOffset? SubmittedAt { get; private set; }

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

    /// <summary>Records that the employee has just sent their preferences in. Called on every
    /// submission, including one that changes nothing, because "they confirmed this is still true"
    /// is itself the answer a planner is after.</summary>
    public void MarkSubmitted(DateTimeOffset at) => SubmittedAt = at;
}
