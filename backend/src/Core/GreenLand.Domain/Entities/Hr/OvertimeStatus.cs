namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §45's workflow: Request -&gt; Approval -&gt; Attendance Validation -&gt; (Payroll, out of
/// scope until a Payroll module exists) -- <see cref="Validated"/> is as far as this build takes it.</summary>
public enum OvertimeStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Validated = 4
}
