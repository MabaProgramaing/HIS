using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>What an intercompany transaction is (spec §49). Every kind but <see cref="Settlement"/> is a charge:
/// the providing company is owed money by the receiving one.</summary>
public enum IntercompanyTransactionType
{
    /// <summary>Company A sells goods to company B.</summary>
    Sale = 1,

    /// <summary>A renders a service to B (management fee, shared staff, IT...).</summary>
    Service = 2,

    /// <summary>A passes on a cost it paid on B's behalf.</summary>
    CostRecharge = 3,

    /// <summary>A lends B money.</summary>
    Loan = 4,

    /// <summary>B pays down what it owes A: cash moves and the due-from/due-to balances shrink.</summary>
    Settlement = 5,
}

public enum IntercompanyTransactionStatus
{
    Draft = 1,
    Posted = 2,
    Voided = 3,
    Cancelled = 4,
}

/// <summary>
/// A transaction between two companies of the group (spec §49), posted as one journal entry that is balanced for each
/// company on its own. For a charge the providing company (<see cref="FromCompanyId"/>) debits its Due From and credits
/// <see cref="FromAccountId"/> (revenue, a recovery or a loan asset); the receiving company (<see cref="ToCompanyId"/>)
/// debits <see cref="ToAccountId"/> (expense, stock or cash) and credits its Due To. A settlement runs the other way:
/// the receiving company pays (Dr Due To / Cr its cash account) and the providing company collects (Dr its cash account /
/// Cr Due From). Every line carries its company; the due-from/due-to lines, and for trading kinds the revenue/expense
/// lines, also carry the other company as trading partner, which is what lets the intercompany reconciliation pair the
/// two sides and consolidation eliminate them (spec §50). Cash moved by a loan or settlement is real group cash, so it
/// is never tagged. Amounts are in the base currency, which every company of the group shares.
/// </summary>
public sealed class IntercompanyTransaction : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public IntercompanyTransactionType Type { get; private set; }

    public Guid FromCompanyId { get; private set; }

    public Guid ToCompanyId { get; private set; }

    public DateOnly TransactionDate { get; private set; }

    public Guid FiscalPeriodId { get; private set; }

    public decimal Amount { get; private set; }

    public string? Description { get; private set; }

    /// <summary>The providing company's own side: revenue/recovery/loan receivable for a charge, its cash account for a settlement.</summary>
    public Guid FromAccountId { get; private set; }

    /// <summary>The receiving company's own side: expense/stock/cash received for a charge, its cash account for a settlement.</summary>
    public Guid ToAccountId { get; private set; }

    public Guid DueFromAccountId { get; private set; }

    public Guid DueToAccountId { get; private set; }

    public IntercompanyTransactionStatus Status { get; private set; }

    public Guid? JournalEntryId { get; private set; }

    public Guid? VoidJournalEntryId { get; private set; }

    public bool IsSettlement => Type == IntercompanyTransactionType.Settlement;

    /// <summary>A sale, service or recharge is intercompany trading: both companies' own sides are revenue/expense, and
    /// consolidation eliminates them along with the due balances. A loan or settlement moves balance-sheet money.</summary>
    public bool IsTrading => Type is IntercompanyTransactionType.Sale or IntercompanyTransactionType.Service or IntercompanyTransactionType.CostRecharge;

    private IntercompanyTransaction()
    {
    }

    public static IntercompanyTransaction Create(
        Func<Guid, string> numberFactory,
        IntercompanyTransactionType type,
        Guid fromCompanyId,
        Guid toCompanyId,
        DateOnly transactionDate,
        Guid fiscalPeriodId,
        decimal amount,
        Guid fromAccountId,
        Guid toAccountId,
        Guid dueFromAccountId,
        Guid dueToAccountId,
        string? description = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (!Enum.IsDefined(type))
            throw new ArgumentException("Intercompany transaction type must be a recognized value.", nameof(type));

        if (fromCompanyId == Guid.Empty || toCompanyId == Guid.Empty)
            throw new ArgumentException("Both companies are required.", nameof(fromCompanyId));

        if (fromCompanyId == toCompanyId)
            throw new ArgumentException("An intercompany transaction needs two different companies.", nameof(toCompanyId));

        if (fiscalPeriodId == Guid.Empty)
            throw new ArgumentException("Fiscal period is required.", nameof(fiscalPeriodId));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Amount must be greater than zero.");

        if (fromAccountId == Guid.Empty || toAccountId == Guid.Empty || dueFromAccountId == Guid.Empty || dueToAccountId == Guid.Empty)
            throw new ArgumentException("Every account is required.", nameof(fromAccountId));

        if (dueFromAccountId == dueToAccountId)
            throw new ArgumentException("Due From and Due To must be different accounts, or the two sides could not be told apart.", nameof(dueToAccountId));

        var transaction = new IntercompanyTransaction
        {
            Type = type,
            FromCompanyId = fromCompanyId,
            ToCompanyId = toCompanyId,
            TransactionDate = transactionDate,
            FiscalPeriodId = fiscalPeriodId,
            Amount = amount,
            FromAccountId = fromAccountId,
            ToAccountId = toAccountId,
            DueFromAccountId = dueFromAccountId,
            DueToAccountId = dueToAccountId,
            Description = description?.Trim(),
            Status = IntercompanyTransactionStatus.Draft,
        };

        var number = numberFactory(transaction.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Number is required.", nameof(numberFactory));

        transaction.Number = number.Trim();
        return transaction;
    }

    /// <summary>The four lines of the entry, each with its company; see the type's remarks for which carry a partner.</summary>
    public IReadOnlyList<IntercompanyLeg> Legs()
    {
        Guid? fromPartnerOnOwnSide = IsTrading ? ToCompanyId : null;
        Guid? toPartnerOnOwnSide = IsTrading ? FromCompanyId : null;

        return IsSettlement
            ? [
                new(ToCompanyId, FromCompanyId, DueToAccountId, Amount, 0m),
                new(ToCompanyId, null, ToAccountId, 0m, Amount),
                new(FromCompanyId, null, FromAccountId, Amount, 0m),
                new(FromCompanyId, ToCompanyId, DueFromAccountId, 0m, Amount),
            ]
            : [
                new(FromCompanyId, ToCompanyId, DueFromAccountId, Amount, 0m),
                new(FromCompanyId, fromPartnerOnOwnSide, FromAccountId, 0m, Amount),
                new(ToCompanyId, toPartnerOnOwnSide, ToAccountId, Amount, 0m),
                new(ToCompanyId, FromCompanyId, DueToAccountId, 0m, Amount),
            ];
    }

    public void MarkPosted(Guid journalEntryId)
    {
        if (Status != IntercompanyTransactionStatus.Draft)
            throw new InvalidOperationException($"Cannot post an intercompany transaction in {Status} status.");

        Status = IntercompanyTransactionStatus.Posted;
        JournalEntryId = journalEntryId;
    }

    public void MarkVoided(Guid reversalJournalEntryId)
    {
        if (Status != IntercompanyTransactionStatus.Posted)
            throw new InvalidOperationException($"Cannot void an intercompany transaction in {Status} status.");

        Status = IntercompanyTransactionStatus.Voided;
        VoidJournalEntryId = reversalJournalEntryId;
    }

    public void Cancel()
    {
        if (Status != IntercompanyTransactionStatus.Draft)
            throw new InvalidOperationException($"Cannot cancel an intercompany transaction in {Status} status -- a posted one is voided.");

        Status = IntercompanyTransactionStatus.Cancelled;
    }
}

/// <summary>One line of an intercompany entry: which company books it, against which partner.</summary>
public sealed record IntercompanyLeg(Guid CompanyId, Guid? PartnerId, Guid AccountId, decimal Debit, decimal Credit);
