using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A bank/cash account subledger record (spec §31 Bank Management), linked to the GL
/// <see cref="Account"/> that actually carries its balance (mirrors how <see cref="Customer"/>/
/// <see cref="Supplier"/> sit above their AR/AP control accounts). The application layer enforces
/// that the linked account is an active, posting, <c>IsCashAccount</c> account -- that check needs
/// a DB lookup, so it isn't done here, the same division of responsibility <see cref="Account"/>'s
/// own posting-account check follows.</summary>
public sealed class BankAccount : AuditableEntity
{
    /// <summary>The group company this bank account belongs to (spec §47); null in a single-company setup. Deposits, withdrawals, transfers and cheques through it post to this company's books.</summary>
    public Guid? CompanyId { get; private set; }

    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string BankName { get; private set; } = null!;

    public string AccountNumber { get; private set; } = null!;

    public string? Iban { get; private set; }

    public string? Swift { get; private set; }

    public Guid GlAccountId { get; private set; }

    /// <summary>The currency the account is held in (spec §44); null for the base currency. Its deposits, withdrawals and
    /// transfers are in this currency and convert to the base currency at the rate of their day.</summary>
    public string? CurrencyCode { get; private set; }

    public bool IsActive { get; private set; } = true;

    private BankAccount()
    {
    }

    public void SetCurrency(string? currencyCode) =>
        CurrencyCode = string.IsNullOrWhiteSpace(currencyCode) ? null : currencyCode.Trim().ToUpperInvariant();

    public static BankAccount Create(
        string code, string name, string bankName, string accountNumber, Guid glAccountId, string? iban = null, string? swift = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Bank account code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Bank account name is required.", nameof(name));

        if (string.IsNullOrWhiteSpace(bankName))
            throw new ArgumentException("Bank name is required.", nameof(bankName));

        if (string.IsNullOrWhiteSpace(accountNumber))
            throw new ArgumentException("Account number is required.", nameof(accountNumber));

        if (glAccountId == Guid.Empty)
            throw new ArgumentException("A linked GL account is required.", nameof(glAccountId));

        return new BankAccount
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            BankName = bankName.Trim(),
            AccountNumber = accountNumber.Trim(),
            GlAccountId = glAccountId,
            Iban = string.IsNullOrWhiteSpace(iban) ? null : iban.Trim(),
            Swift = string.IsNullOrWhiteSpace(swift) ? null : swift.Trim()
        };
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;

    /// <summary>Which group company the bank account belongs to, or none.</summary>
    public void AssignCompany(Guid? companyId)
    {
        if (companyId == Guid.Empty)
            throw new ArgumentException("Company cannot be an empty id.", nameof(companyId));

        CompanyId = companyId;
    }
}
