using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One immutable punch event from a device, mobile app, web clock, or manual/imported entry
/// (spec §33). Deliberately append-only -- no Update/Delete -- since raw biometric punches must never be
/// modified; corrections go through an <see cref="AttendanceAdjustmentRequest"/> instead, which only ever
/// overlays the calculated <see cref="AttendanceRecord"/>.</summary>
public sealed class RawAttendanceTransaction : AuditableEntity
{
    public Guid? DeviceId { get; private set; }

    public Guid EmployeeId { get; private set; }

    public DateTimeOffset PunchTimestamp { get; private set; }

    public PunchType PunchType { get; private set; }

    public AttendanceSource Source { get; private set; }

    public string? Location { get; private set; }

    public string? RawData { get; private set; }

    /// <summary>The ingesting caller's idempotency key, or null when it claimed none. Read by
    /// <c>IngestDevicePunchesCommandHandler</c> to refuse a batch that has already been ingested
    /// (HIS-192).</summary>
    public Guid? ImportBatchId { get; private set; }

    public DateTimeOffset ReceivedAt { get; private set; }

    private RawAttendanceTransaction()
    {
    }

    public static RawAttendanceTransaction Create(
        Guid? deviceId,
        Guid employeeId,
        DateTimeOffset punchTimestamp,
        PunchType punchType,
        AttendanceSource source,
        string? location,
        string? rawData,
        Guid? importBatchId,
        DateTimeOffset receivedAt)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        return new RawAttendanceTransaction
        {
            DeviceId = deviceId,
            EmployeeId = employeeId,
            PunchTimestamp = punchTimestamp,
            PunchType = punchType,
            Source = source,
            Location = string.IsNullOrWhiteSpace(location) ? null : location.Trim(),
            RawData = string.IsNullOrWhiteSpace(rawData) ? null : rawData,
            ImportBatchId = importBatchId,
            ReceivedAt = receivedAt
        };
    }
}
