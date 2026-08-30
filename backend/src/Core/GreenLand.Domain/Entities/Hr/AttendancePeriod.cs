using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §13.5's "Period Closing" concept, previously entirely absent -- a facility-scoped window
/// of dates whose <see cref="AttendanceRecord"/>/<see cref="RawAttendanceTransaction"/> data stops being
/// silently recalculable once it reaches <see cref="AttendancePeriodStatus.Closed"/>. A late correction
/// from that point on must go through a real <see cref="AttendanceAdjustmentRequest"/> instead (spec's own
/// "controlled adjustment record" wording) -- see the enforcement in <c>RecordManualPunchCommandHandler</c>,
/// <c>IngestDevicePunchesCommandHandler</c>, and <c>RecalculateAttendanceCommandHandler</c>, which
/// deliberately does NOT apply to <c>ApproveAttendanceAdjustmentCommandHandler</c> (the sanctioned
/// correction path the spec explicitly carves out).</summary>
public sealed class AttendancePeriod : AuditableEntity
{
    public Guid FacilityId { get; private set; }

    public DateOnly PeriodStart { get; private set; }

    public DateOnly PeriodEnd { get; private set; }

    public AttendancePeriodStatus Status { get; private set; }

    public DateTimeOffset? ReviewStartedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public DateTimeOffset? ExportedAt { get; private set; }

    private AttendancePeriod()
    {
    }

    public static AttendancePeriod Create(Guid facilityId, DateOnly periodStart, DateOnly periodEnd)
    {
        if (facilityId == Guid.Empty)
            throw new ArgumentException("Facility is required.", nameof(facilityId));

        if (periodEnd < periodStart)
            throw new ArgumentException("Period end cannot be before period start.", nameof(periodEnd));

        return new AttendancePeriod
        {
            FacilityId = facilityId,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            Status = AttendancePeriodStatus.Open
        };
    }

    public void SubmitForReview(DateTimeOffset reviewStartedAt)
    {
        if (Status != AttendancePeriodStatus.Open)
            throw new InvalidOperationException("Only an open attendance period can be submitted for review.");

        Status = AttendancePeriodStatus.Review;
        ReviewStartedAt = reviewStartedAt;
    }

    /// <summary>The point past which spec §13.5 says the period "cannot be silently changed" -- see the
    /// enforcement points named on this class's own doc comment.</summary>
    public void Close(DateTimeOffset closedAt)
    {
        if (Status != AttendancePeriodStatus.Review)
            throw new InvalidOperationException("Only an attendance period under review can be closed.");

        Status = AttendancePeriodStatus.Closed;
        ClosedAt = closedAt;
    }

    public void MarkExported(DateTimeOffset exportedAt)
    {
        if (Status != AttendancePeriodStatus.Closed)
            throw new InvalidOperationException("Only a closed attendance period can be marked exported.");

        Status = AttendancePeriodStatus.Exported;
        ExportedAt = exportedAt;
    }
}
