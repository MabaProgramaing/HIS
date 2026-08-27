using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A node in the Chart of Accounts (spec §2). Hierarchy is expressed via <see cref="ParentAccountId"/>
/// -- a non-posting account (e.g. "Current Assets") groups its children for reporting; only a posting
/// account may appear on a <see cref="JournalEntryLine"/>. That check needs a DB lookup of the account,
/// so it's enforced by the posting engine (application layer), not here.</summary>
public sealed class Account : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public AccountType Type { get; private set; }

    public Guid? ParentAccountId { get; private set; }

    public bool IsPostingAccount { get; private set; }

    public bool IsActive { get; private set; } = true;

    /// <summary>Marks this account as representing cash or a bank/cash-equivalent balance for the
    /// Cash Flow Statement (spec §6) -- a Journal Entry line on a cash account is what makes an
    /// entry "cash-touching" in the first place. Mutually exclusive with <see cref="CashFlowCategory"/>:
    /// a cash account's own movements aren't themselves categorized, only the non-cash counterpart
    /// side of the same entry is.</summary>
    public bool IsCashAccount { get; private set; }

    /// <summary>Which Cash Flow Statement section this account's activity belongs to when it's the
    /// non-cash counterpart of an entry that also touched a cash account (see <see cref="IsCashAccount"/>).
    /// Null means "not yet classified" -- such activity still shows up in the statement, in an
    /// Uncategorized section, rather than being silently dropped and breaking the reconciliation to
    /// the actual change in cash.</summary>
    public CashFlowCategory? CashFlowCategory { get; private set; }

    /// <summary>Debit-normal for Asset/Expense, credit-normal for Liability/Equity/Revenue (spec §1) --
    /// derived from <see cref="Type"/>, never stored separately, so it can't drift out of sync with it.</summary>
    public NormalBalance NormalBalance => Type is AccountType.Asset or AccountType.Expense
        ? NormalBalance.Debit
        : NormalBalance.Credit;

    private Account()
    {
    }

    public static Account Create(
        string code, string name, AccountType type, bool isPostingAccount, Guid? parentAccountId = null,
        bool isCashAccount = false, CashFlowCategory? cashFlowCategory = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Account code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Account name is required.", nameof(name));

        if (isCashAccount && cashFlowCategory is not null)
            throw new ArgumentException("A cash account cannot also have a cash flow category.", nameof(cashFlowCategory));

        return new Account
        {
            Code = code.Trim(),
            Name = name.Trim(),
            Type = type,
            IsPostingAccount = isPostingAccount,
            ParentAccountId = parentAccountId,
            IsCashAccount = isCashAccount,
            CashFlowCategory = cashFlowCategory
        };
    }

    /// <summary>Retags an existing account's Cash Flow Statement classification (see
    /// <see cref="IsCashAccount"/>/<see cref="CashFlowCategory"/>) -- needed because a chart of
    /// accounts is usually built before anyone thinks about cash flow reporting, so accounts created
    /// before this existed need a way to be classified after the fact.</summary>
    public void Reclassify(bool isCashAccount, CashFlowCategory? cashFlowCategory)
    {
        if (isCashAccount && cashFlowCategory is not null)
            throw new ArgumentException("A cash account cannot also have a cash flow category.", nameof(cashFlowCategory));

        IsCashAccount = isCashAccount;
        CashFlowCategory = cashFlowCategory;
    }

    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Account name is required.", nameof(name));

        Name = name.Trim();
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
