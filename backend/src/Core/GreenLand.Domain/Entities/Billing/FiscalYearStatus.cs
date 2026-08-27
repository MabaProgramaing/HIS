namespace GreenLand.Domain.Entities.Billing;

/// <summary>Spec §4. Closed still allows a high-privilege reopen; Locked does not.</summary>
public enum FiscalYearStatus
{
    Open = 1,
    Closed = 2,
    Locked = 3
}
