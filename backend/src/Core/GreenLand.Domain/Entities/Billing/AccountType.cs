namespace GreenLand.Domain.Entities.Billing;

/// <summary>The five root classifications of the accounting equation (spec §2). Category
/// (Current/Fixed Asset, Current/Long-Term Liability, ...) is represented by where an
/// <see cref="Account"/> sits in the Chart of Accounts hierarchy, not by a separate enum.</summary>
public enum AccountType
{
    Asset = 1,
    Liability = 2,
    Equity = 3,
    Revenue = 4,
    Expense = 5
}
