using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One system <see cref="BankTransaction"/> matched into a <see cref="BankStatementLine"/>'s
/// own match group (spec §34 Manual Matching). A line can hold more than one of these -- several
/// transactions clearing together as a single bank line, spec §34's one-to-many matching -- but a
/// given transaction can only ever belong to one match group across every reconciliation, enforced by
/// a unique index on <see cref="BankTransactionId"/> the same way <c>MatchedBankTransactionId</c>'s
/// own unique index did before this entity existed.</summary>
public sealed class BankStatementLineMatch : AuditableEntity
{
    public Guid BankStatementLineId { get; private set; }

    public Guid BankTransactionId { get; private set; }

    private BankStatementLineMatch()
    {
    }

    internal static BankStatementLineMatch Create(Guid bankTransactionId)
    {
        if (bankTransactionId == Guid.Empty)
            throw new ArgumentException("Bank transaction is required.", nameof(bankTransactionId));

        return new BankStatementLineMatch
        {
            BankTransactionId = bankTransactionId
        };
    }

    internal void AssignToStatementLine(Guid bankStatementLineId) => BankStatementLineId = bankStatementLineId;
}
