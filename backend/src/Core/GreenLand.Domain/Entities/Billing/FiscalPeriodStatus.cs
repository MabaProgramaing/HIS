namespace GreenLand.Domain.Entities.Billing;

/// <summary>Spec §4. SoftClosed blocks new-transaction entry but still allows adjustments; Closed
/// blocks everything short of a high-privilege reopen; Locked never reopens.</summary>
public enum FiscalPeriodStatus
{
    Open = 1,
    SoftClosed = 2,
    Closed = 3,
    Locked = 4
}
