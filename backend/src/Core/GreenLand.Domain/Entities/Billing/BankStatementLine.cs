using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One line from an externally-issued bank statement (spec §34 Bank Reconciliation),
/// manually entered rather than imported (spec §35 Bank Statement Import is a separate, not-yet-built
/// slice). <see cref="Amount"/> is signed from the bank's own point of view -- positive for a
/// deposit/credit, negative for a withdrawal/debit -- mirroring how a real statement prints it,
/// rather than splitting into separate debit/credit columns the way a <see cref="JournalEntryLine"/>
/// does. <see cref="Matches"/> links this line to the system's own <see cref="BankTransaction"/>s it
/// corresponds to -- one or more (spec §34's one-to-many matching: several transactions clearing
/// together as a single bank line); empty means the bank shows this line but the books don't yet
/// (e.g. an undetected bank fee) or it simply hasn't been matched yet. Matching is all-or-nothing per
/// line -- there is no "unmatch just one transaction out of a multi-match group," the same
/// "simplest version that's still real" reasoning behind every other ledger-adjacent entity this
/// session: fixing a mistaken match means unmatching the whole line and rematching it correctly.</summary>
public sealed class BankStatementLine : AuditableEntity
{
    public Guid BankReconciliationId { get; private set; }

    public DateOnly TransactionDate { get; private set; }

    public string? Description { get; private set; }

    public decimal Amount { get; private set; }

    public string? ReferenceNumber { get; private set; }

    private readonly List<BankStatementLineMatch> _matches = [];

    public IReadOnlyCollection<BankStatementLineMatch> Matches => _matches.AsReadOnly();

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

    internal void Match(IReadOnlyList<Guid> bankTransactionIds)
    {
        if (_matches.Count > 0)
            throw new InvalidOperationException("This statement line is already matched to a transaction -- unmatch it first.");

        if (bankTransactionIds.Count == 0)
            throw new ArgumentException("At least one bank transaction is required.", nameof(bankTransactionIds));

        foreach (var transactionId in bankTransactionIds)
        {
            var match = BankStatementLineMatch.Create(transactionId);
            match.AssignToStatementLine(Id);
            _matches.Add(match);
        }
    }

    internal void Unmatch()
    {
        if (_matches.Count == 0)
            throw new InvalidOperationException("This statement line is not matched to any transaction.");

        _matches.Clear();
    }
}
