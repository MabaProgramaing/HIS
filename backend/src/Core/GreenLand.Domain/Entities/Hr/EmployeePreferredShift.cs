using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One <see cref="Shift"/> an employee has flagged as a scheduling preference (spec §162), a child row of <see cref="EmployeePreference"/>.</summary>
public sealed class EmployeePreferredShift : AuditableEntity
{
    public Guid EmployeePreferenceId { get; private set; }

    public Guid ShiftId { get; private set; }

    private EmployeePreferredShift()
    {
    }

    public static EmployeePreferredShift Create(Guid employeePreferenceId, Guid shiftId)
    {
        if (employeePreferenceId == Guid.Empty)
            throw new ArgumentException("Employee preference is required.", nameof(employeePreferenceId));

        if (shiftId == Guid.Empty)
            throw new ArgumentException("Shift is required.", nameof(shiftId));

        return new EmployeePreferredShift { EmployeePreferenceId = employeePreferenceId, ShiftId = shiftId };
    }
}
