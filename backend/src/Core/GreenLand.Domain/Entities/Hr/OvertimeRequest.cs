using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §45's overtime workflow: Employee/Manager Request -&gt; Approval -&gt; Attendance
/// Validation -&gt; Payroll. <see cref="ValidatedActualMinutes"/> is cross-checked against the real
/// <see cref="AttendanceRecord.OvertimeMinutes"/> the Attendance Engine already computed for that day
/// (Phase 5) -- the "prevent duplicate overtime payments" requirement is enforced by the Application layer
/// rejecting a second non-rejected request for the same employee/date, not a field on this entity.</summary>
public sealed class OvertimeRequest : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public Guid RequestedByEmployeeId { get; private set; }

    public OvertimeType Type { get; private set; }

    public DateOnly OvertimeDate { get; private set; }

    public decimal RequestedHours { get; private set; }

    public string? Reason { get; private set; }

    public OvertimeStatus Status { get; private set; }

    public Guid? ApproverId { get; private set; }

    public string? ApprovalComments { get; private set; }

    public DateTimeOffset? ApprovedAt { get; private set; }

    public int? ValidatedActualMinutes { get; private set; }

    public DateTimeOffset? ValidatedAt { get; private set; }

    private OvertimeRequest()
    {
    }

    public static OvertimeRequest Create(
        Guid employeeId, Guid requestedByEmployeeId, OvertimeType type, DateOnly overtimeDate, decimal requestedHours, string? reason)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (requestedByEmployeeId == Guid.Empty)
            throw new ArgumentException("Requested-by employee is required.", nameof(requestedByEmployeeId));

        if (requestedHours <= 0)
            throw new ArgumentException("Requested hours must be greater than zero.", nameof(requestedHours));

        return new OvertimeRequest
        {
            EmployeeId = employeeId,
            RequestedByEmployeeId = requestedByEmployeeId,
            Type = type,
            OvertimeDate = overtimeDate,
            RequestedHours = requestedHours,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            Status = OvertimeStatus.Pending
        };
    }

    public void Approve(Guid approverId, string? comments, DateTimeOffset approvedAt)
    {
        if (Status != OvertimeStatus.Pending)
            throw new InvalidOperationException("Only a pending overtime request can be approved.");

        Status = OvertimeStatus.Approved;
        ApproverId = approverId;
        ApprovalComments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim();
        ApprovedAt = approvedAt;
    }

    public void Reject(Guid approverId, string? comments, DateTimeOffset approvedAt)
    {
        if (Status != OvertimeStatus.Pending)
            throw new InvalidOperationException("Only a pending overtime request can be rejected.");

        Status = OvertimeStatus.Rejected;
        ApproverId = approverId;
        ApprovalComments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim();
        ApprovedAt = approvedAt;
    }

    public void ValidateAgainstAttendance(int actualMinutes, DateTimeOffset validatedAt)
    {
        if (Status != OvertimeStatus.Approved)
            throw new InvalidOperationException("Only an approved overtime request can be validated.");

        Status = OvertimeStatus.Validated;
        ValidatedActualMinutes = actualMinutes;
        ValidatedAt = validatedAt;
    }
}
