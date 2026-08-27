using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One day of the week an employee has flagged as a preferred day off (spec §162), a child row of <see cref="EmployeePreference"/>.</summary>
public sealed class EmployeePreferredDayOff : AuditableEntity
{
    public Guid EmployeePreferenceId { get; private set; }

    public DayOfWeek DayOfWeek { get; private set; }

    private EmployeePreferredDayOff()
    {
    }

    public static EmployeePreferredDayOff Create(Guid employeePreferenceId, DayOfWeek dayOfWeek)
    {
        if (employeePreferenceId == Guid.Empty)
            throw new ArgumentException("Employee preference is required.", nameof(employeePreferenceId));

        return new EmployeePreferredDayOff { EmployeePreferenceId = employeePreferenceId, DayOfWeek = dayOfWeek };
    }
}
