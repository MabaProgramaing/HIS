namespace GreenLand.Domain.Entities.Hr;

/// <summary>Used only when <see cref="PayrollComponent.CalculationMethod"/> is
/// <see cref="PayrollCalculationMethod.SourceEventAmount"/> -- the three places earlier phases already
/// captured a real, ready-to-consume amount waiting for payroll to pay it out.</summary>
public enum PayrollSourceEventType
{
    CallBackCompensation = 1,
    OnCallAllowance = 2,
    LeaveEncashment = 3
}
