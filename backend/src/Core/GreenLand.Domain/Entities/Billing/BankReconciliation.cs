using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One reconciliation session for a <see cref="BankAccount"/> against a real bank statement
/// as of <see cref="StatementDate"/> (spec §34 Bank Reconciliation). Matching (§34's Manual Matching)
/// supports one-to-many (several transactions clearing as a single bank line, spec §34) via
/// <see cref="BankStatementLine.Matches"/>; a given transaction can still only ever belong to one
/// line's match group at a time. <see cref="Complete"/> is
/// allowed with unmatched lines still outstanding: an incomplete match is exactly what Difference
/// Detection/Bank Fees Detection/Missing Transaction Detection (§34) are for, not something this
/// entity should block on -- the application layer's read side surfaces the gap instead.</summary>
public sealed class BankReconciliation : AuditableEntity
{
    public Guid BankAccountId { get; private set; }

    public DateOnly StatementDate { get; private set; }

    public decimal StatementEndingBalance { get; private set; }

    public BankReconciliationStatus Status { get; private set; }

    private readonly List<BankStatementLine> _statementLines = [];

    public IReadOnlyCollection<BankStatementLine> StatementLines => _statementLines.AsReadOnly();

    private BankReconciliation()
    {
    }

    public static BankReconciliation Create(Guid bankAccountId, DateOnly statementDate, decimal statementEndingBalance)
    {
        if (bankAccountId == Guid.Empty)
            throw new ArgumentException("Bank account is required.", nameof(bankAccountId));

        return new BankReconciliation
        {
            BankAccountId = bankAccountId,
            StatementDate = statementDate,
            StatementEndingBalance = statementEndingBalance,
            Status = BankReconciliationStatus.InProgress
        };
    }

    public BankStatementLine AddStatementLine(DateOnly transactionDate, string? description, decimal amount, string? referenceNumber)
    {
        if (Status != BankReconciliationStatus.InProgress)
            throw new InvalidOperationException($"Cannot add a statement line to a reconciliation in {Status} status.");

        var line = BankStatementLine.Create(transactionDate, description, amount, referenceNumber);
        line.AssignToReconciliation(Id);
        _statementLines.Add(line);
        return line;
    }

    public void MatchLine(Guid statementLineId, IReadOnlyList<Guid> bankTransactionIds)
    {
        if (Status != BankReconciliationStatus.InProgress)
            throw new InvalidOperationException($"Cannot match a line on a reconciliation in {Status} status.");

        FindLine(statementLineId).Match(bankTransactionIds);
    }

    public void UnmatchLine(Guid statementLineId)
    {
        if (Status != BankReconciliationStatus.InProgress)
            throw new InvalidOperationException($"Cannot unmatch a line on a reconciliation in {Status} status.");

        FindLine(statementLineId).Unmatch();
    }

    public void Complete()
    {
        if (Status != BankReconciliationStatus.InProgress)
            throw new InvalidOperationException($"Cannot complete a reconciliation in {Status} status.");

        Status = BankReconciliationStatus.Completed;
    }

    private BankStatementLine FindLine(Guid statementLineId) =>
        _statementLines.FirstOrDefault(l => l.Id == statementLineId)
            ?? throw new ArgumentException("Statement line was not found on this reconciliation.", nameof(statementLineId));
}
