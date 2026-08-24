using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One real call received during an <see cref="OnCallAssignment"/> window (spec §43) --
/// call/response/arrival timestamps plus the resulting work duration and allowance.</summary>
public sealed class OnCallActivation : AuditableEntity
{
    public Guid OnCallAssignmentId { get; private set; }

    public DateTimeOffset CallTime { get; private set; }

    public DateTimeOffset? ResponseTime { get; private set; }

    public DateTimeOffset? ArrivalTime { get; private set; }

    public int? WorkDurationMinutes { get; private set; }

    public decimal? Allowance { get; private set; }

    private OnCallActivation()
    {
    }

    public static OnCallActivation Create(Guid onCallAssignmentId, DateTimeOffset callTime)
    {
        if (onCallAssignmentId == Guid.Empty)
            throw new ArgumentException("On-call assignment is required.", nameof(onCallAssignmentId));

        return new OnCallActivation
        {
            OnCallAssignmentId = onCallAssignmentId,
            CallTime = callTime
        };
    }

    public void RecordResponse(DateTimeOffset responseTime) => ResponseTime = responseTime;

    public void RecordArrival(DateTimeOffset arrivalTime, int? workDurationMinutes, decimal? allowance)
    {
        ArrivalTime = arrivalTime;
        WorkDurationMinutes = workDurationMinutes;
        Allowance = allowance;
    }
}
