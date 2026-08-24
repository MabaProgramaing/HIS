namespace GreenLand.Domain.Entities.Hr;

/// <summary>Whether a <see cref="PayrollComponent"/> adds to gross pay, subtracts from net pay, or is an
/// employer-side cost that never touches the employee's own pay (spec §51-52, §56's payslip sections).</summary>
public enum PayrollComponentType
{
    Earning = 1,
    Deduction = 2,
    EmployerContribution = 3
}
