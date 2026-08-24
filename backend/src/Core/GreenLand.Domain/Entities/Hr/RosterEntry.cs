using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One employee scheduled onto one shift on one date within a <see cref="RosterPeriod"/>. A null
/// <see cref="EmployeeId"/> represents an open/unfilled shift the Shift Marketplace (spec §42) can post for
/// pickup.</summary>
public sealed class RosterEntry : AuditableEntity
{
    public Guid RosterPeriodId { get; private set; }

    public Guid? EmployeeId { get; private set; }

    public Guid ShiftId { get; private set; }

    public DateOnly EntryDate { get; private set; }

    public string? Notes { get; private set; }

    private RosterEntry()
    {
    }

    public static RosterEntry Create(Guid rosterPeriodId, Guid? employeeId, Guid shiftId, DateOnly entryDate, string? notes)
    {
        if (rosterPeriodId == Guid.Empty)
            throw new ArgumentException("Roster period is required.", nameof(rosterPeriodId));

        if (shiftId == Guid.Empty)
            throw new ArgumentException("Shift is required.", nameof(shiftId));

        return new RosterEntry
        {
            RosterPeriodId = rosterPeriodId,
            EmployeeId = employeeId,
            ShiftId = shiftId,
            EntryDate = entryDate,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
        };
    }

    public void Reassign(Guid? employeeId)
    {
        EmployeeId = employeeId;
    }

    public void UpdateNotes(string? notes)
    {
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }
}
