namespace GreenLand.Domain.Entities.Hr;

/// <summary>The payslip-level immutability gate spec §128 requires: once <see cref="Locked"/>, a payslip
/// has no numeric-edit path at all -- only <see cref="Void"/> or <see cref="Reversed"/>.</summary>
public enum PayslipStatus
{
    Calculated = 1,
    Locked = 2,
    Voided = 3,
    Reversed = 4
}
