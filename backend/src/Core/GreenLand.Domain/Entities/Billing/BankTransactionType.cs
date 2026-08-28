namespace GreenLand.Domain.Entities.Billing;

/// <summary>Direction of a <see cref="BankTransaction"/> against its own <see cref="BankAccount"/>.
/// A transfer posts one row on each side (<see cref="TransferOut"/> on the source,
/// <see cref="TransferIn"/> on the destination) sharing the same <see cref="BankTransaction.JournalEntryId"/>,
/// so each account's own history reads correctly without needing to know it was part of a transfer.</summary>
public enum BankTransactionType
{
    Deposit,
    Withdrawal,
    TransferIn,
    TransferOut
}
