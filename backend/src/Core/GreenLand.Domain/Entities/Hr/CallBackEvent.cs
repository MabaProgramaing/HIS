using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>An emergency call-back (spec §44) -- an off-duty employee called in unexpectedly. "Integrate
/// automatically with payroll" is honestly out of scope until a Payroll module exists (a later phase);
/// <see cref="WorkedHours"/>/<see cref="Compensation"/> are captured here as the real, ready-to-consume
/// data a future payroll integration would read.</summary>
public sealed class CallBackEvent : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public DateTimeOffset CallTime { get; private set; }

    public Guid CalledByEmployeeId { get; private set; }

    public string Reason { get; private set; } = null!;

    public DateTimeOffset? ArrivalAt { get; private set; }

    public DateTimeOffset? DepartureAt { get; private set; }

    public decimal? WorkedHours { get; private set; }

    public decimal? Compensation { get; private set; }

    public CallBackStatus Status { get; private set; }

    private CallBackEvent()
    {
    }

    public static CallBackEvent Create(Guid employeeId, DateTimeOffset callTime, Guid calledByEmployeeId, string reason)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (calledByEmployeeId == Guid.Empty)
            throw new ArgumentException("Called-by employee is required.", nameof(calledByEmployeeId));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Reason is required.", nameof(reason));

        return new CallBackEvent
        {
            EmployeeId = employeeId,
            CallTime = callTime,
            CalledByEmployeeId = calledByEmployeeId,
            Reason = reason.Trim(),
            Status = CallBackStatus.Pending
        };
    }

    public void RecordAttendance(DateTimeOffset arrivalAt, DateTimeOffset departureAt, decimal workedHours, decimal? compensation)
    {
        if (departureAt <= arrivalAt)
            throw new ArgumentException("Departure must be after arrival.", nameof(departureAt));

        ArrivalAt = arrivalAt;
        DepartureAt = departureAt;
        WorkedHours = workedHours;
        Compensation = compensation;
    }

    public void Approve()
    {
        if (Status != CallBackStatus.Pending)
            throw new InvalidOperationException("Only a pending call-back can be approved.");

        Status = CallBackStatus.Approved;
    }

    public void Reject()
    {
        if (Status != CallBackStatus.Pending)
            throw new InvalidOperationException("Only a pending call-back can be rejected.");

        Status = CallBackStatus.Rejected;
    }
}
