using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One line from an externally-issued bank statement (spec §34 Bank Reconciliation),
/// manually entered rather than imported (spec §35 Bank Statement Import is a separate, not-yet-built
/// slice). <see cref="Amount"/> is signed from the bank's own point of view -- positive for a
/// deposit/credit, negative for a withdrawal/debit -- mirroring how a real statement prints it,
/// rather than splitting into separate debit/credit columns the way a <see cref="JournalEntryLine"/>
/// does. <see cref="MatchedBankTransactionId"/> links this line to the system's own
/// <see cref="BankTransaction"/> it corresponds to; null means the bank shows this line but the
/// books don't yet (e.g. an undetected bank fee) or it simply hasn't been matched yet.</summary>
public sealed class BankStatementLine : AuditableEntity
{
    public Guid BankReconciliationId { get; private set; }

    public DateOnly TransactionDate { get; private set; }

    public string? Description { get; private set; }

    public decimal Amount { get; private set; }

    public string? ReferenceNumber { get; private set; }

    public Guid? MatchedBankTransactionId { get; private set; }

    private BankStatementLine()
    {
    }

    internal static BankStatementLine Create(DateOnly transactionDate, string? description, decimal amount, string? referenceNumber)
    {
        if (amount == 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Statement line amount cannot be zero.");

        return new BankStatementLine
        {
            TransactionDate = transactionDate,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            Amount = amount,
            ReferenceNumber = string.IsNullOrWhiteSpace(referenceNumber) ? null : referenceNumber.Trim()
        };
    }

    internal void AssignToReconciliation(Guid bankReconciliationId) => BankReconciliationId = bankReconciliationId;

    internal void Match(Guid bankTransactionId)
    {
        if (MatchedBankTransactionId is not null)
            throw new InvalidOperationException("This statement line is already matched to a transaction -- unmatch it first.");

        MatchedBankTransactionId = bankTransactionId;
    }

    internal void Unmatch()
    {
        if (MatchedBankTransactionId is null)
            throw new InvalidOperationException("This statement line is not matched to any transaction.");

        MatchedBankTransactionId = null;
    }
}
