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

    /// <summary>Debit-normal for Asset/Expense, credit-normal for Liability/Equity/Revenue (spec §1) --
    /// derived from <see cref="Type"/>, never stored separately, so it can't drift out of sync with it.</summary>
    public NormalBalance NormalBalance => Type is AccountType.Asset or AccountType.Expense
        ? NormalBalance.Debit
        : NormalBalance.Credit;

    private Account()
    {
    }

    public static Account Create(string code, string name, AccountType type, bool isPostingAccount, Guid? parentAccountId = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Account code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Account name is required.", nameof(name));

        return new Account
        {
            Code = code.Trim(),
            Name = name.Trim(),
            Type = type,
            IsPostingAccount = isPostingAccount,
            ParentAccountId = parentAccountId
        };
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
