namespace GreenLand.Domain.Entities.Billing;

/// <summary>Direction/purpose of a <see cref="PettyCashTransaction"/> against its own
/// <see cref="PettyCashFund"/>. Only <see cref="Funding"/>, <see cref="Replenishment"/>, and
/// <see cref="Settlement"/> post their own Journal Entry immediately -- <see cref="Expense"/> is a
/// voucher recorded against the float (imprest system) and only reaches the GL once a
/// <see cref="Replenishment"/> reimburses it, the same deferred-posting shape a real petty cash box
/// works under in practice.</summary>
public enum PettyCashTransactionType
{
    Funding,
    Expense,
    Replenishment,
    Settlement
}
