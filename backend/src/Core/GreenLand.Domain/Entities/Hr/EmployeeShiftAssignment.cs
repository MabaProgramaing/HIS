using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One effective-dated period of an employee's assigned <see cref="Shift"/> -- the same
/// closed-and-reopened ledger shape as <see cref="EmploymentAssignment"/>. This is deliberately the
/// simple "what shift is this employee on" lookup the Attendance Engine needs, not the full rostering
/// calendar (spec §37's Advanced E-Rostering, a later phase).</summary>
public sealed class EmployeeShiftAssignment : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public Guid ShiftId { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public DateOnly? EffectiveTo { get; private set; }

    private EmployeeShiftAssignment()
    {
    }

    public static EmployeeShiftAssignment Open(Guid employeeId, Guid shiftId, DateOnly effectiveFrom)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (shiftId == Guid.Empty)
            throw new ArgumentException("Shift is required.", nameof(shiftId));

        return new EmployeeShiftAssignment
        {
            EmployeeId = employeeId,
            ShiftId = shiftId,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = null
        };
    }

    public void Close(DateOnly effectiveTo)
    {
        if (effectiveTo < EffectiveFrom)
            throw new ArgumentException("Effective-to date cannot be before the period's effective-from date.", nameof(effectiveTo));

        EffectiveTo = effectiveTo;
    }
}
