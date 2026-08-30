using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// Spec §54 Operational Administration gap-analysis finding: a raw punch ingested (device or manual) while
/// its attendance period is already <see cref="AttendancePeriodStatus.Closed"/>/<see cref="AttendancePeriodStatus.Exported"/>
/// is always recorded on <see cref="RawAttendanceTransaction"/> (an immutable historical fact), but its
/// <see cref="AttendanceRecord"/> recalculation is deliberately skipped (see <c>AttendancePeriodGate</c>'s
/// own doc comment) -- with nothing tracking that the skip ever happened. There was no "processed" concept
/// anywhere in the schema to build a real backlog health check against; this is that concept, appended as
/// its own append-only log rather than a mutable flag on <see cref="RawAttendanceTransaction"/>, which this
/// build never updates once written.
///
/// A row here does not necessarily mean the punch is still unprocessed today -- the period may have since
/// reopened and a later recalculation (or a fresh punch for the same day, once reopened) may have already
/// caught up. Current backlog is computed at read time by comparing <see cref="DetectedAt"/> against
/// <see cref="AttendanceRecord.LastCalculatedAt"/> for the same employee/date (see
/// <c>GetAttendanceRecalculationBacklogQuery</c>), the same "append-only log, derive current state by
/// comparison" discipline <see cref="LeaveLedgerEntry"/>/<see cref="LeaveBalance"/> already established,
/// rather than a second mutable "IsResolved" flag this row would need to keep in sync by hand.
/// </summary>
public sealed class SkippedAttendanceRecalculation : AuditableEntity
{
    public Guid RawAttendanceTransactionId { get; private set; }

    public Guid EmployeeId { get; private set; }

    public DateOnly AttendanceDate { get; private set; }

    public DateTimeOffset DetectedAt { get; private set; }

    private SkippedAttendanceRecalculation()
    {
    }

    public static SkippedAttendanceRecalculation Create(Guid rawAttendanceTransactionId, Guid employeeId, DateOnly attendanceDate, DateTimeOffset detectedAt)
    {
        if (rawAttendanceTransactionId == Guid.Empty)
            throw new ArgumentException("Raw attendance transaction is required.", nameof(rawAttendanceTransactionId));

        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        return new SkippedAttendanceRecalculation
        {
            RawAttendanceTransactionId = rawAttendanceTransactionId,
            EmployeeId = employeeId,
            AttendanceDate = attendanceDate,
            DetectedAt = detectedAt
        };
    }
}
