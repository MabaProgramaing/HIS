using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One debit or credit line within a <see cref="JournalEntry"/> (spec §1-2). Carries both the
/// transaction-currency amount and its base-currency equivalent (spec §44) -- <see cref="JournalEntry"/>'s
/// balance invariant is checked on the base-currency amounts, since lines in different transaction
/// currencies can't be summed directly. Converting <see cref="DebitAmount"/>/<see cref="CreditAmount"/>
/// via <see cref="ExchangeRate"/> (rounding, rate source/date) is an application-layer concern (spec §45,
/// §94 Rounding Engine) -- the caller supplies the already-converted base amounts here.</summary>
public sealed class JournalEntryLine : AuditableEntity
{
    public Guid JournalEntryId { get; private set; }

    public Guid AccountId { get; private set; }

    public string? Description { get; private set; }

    public string CurrencyCode { get; private set; } = null!;

    public decimal ExchangeRate { get; private set; }

    public decimal DebitAmount { get; private set; }

    public decimal CreditAmount { get; private set; }

    public decimal BaseCurrencyDebitAmount { get; private set; }

    public decimal BaseCurrencyCreditAmount { get; private set; }

    /// <summary>Accounting dimensions (spec §7) -- all optional so existing lines/callers keep working.
    /// Every dimension spec §7 lists now exists as its own reference table (see <see cref="CostCenter"/>,
    /// <see cref="ProfitCenter"/>, <see cref="Billing.Company"/>, <see cref="Billing.Branch"/>,
    /// <see cref="Billing.Department"/>, <see cref="Billing.Project"/>, <see cref="Billing.BusinessUnit"/>,
    /// <see cref="Billing.Employee"/>, <see cref="Billing.SalesChannel"/>, <see cref="Billing.Region"/>,
    /// <see cref="Billing.Contract"/>, <see cref="Billing.CustomDimension"/>); existence is validated at
    /// the Application layer (<c>JournalEntryBuilder</c>) the same way Cost/Profit Center already were.</summary>
    public Guid? CostCenterId { get; private set; }

    public Guid? ProfitCenterId { get; private set; }

    public Guid? CompanyId { get; private set; }

    public Guid? BranchId { get; private set; }

    public Guid? DepartmentId { get; private set; }

    public Guid? ProjectId { get; private set; }

    public Guid? BusinessUnitId { get; private set; }

    public Guid? EmployeeId { get; private set; }

    public Guid? SalesChannelId { get; private set; }

    public Guid? RegionId { get; private set; }

    public Guid? ContractId { get; private set; }

    public Guid? CustomDimensionId { get; private set; }

    /// <summary>The other group company this line is a transaction with (spec §49, the "trading partner"). Set only
    /// together with <see cref="CompanyId"/>, and never the same company. Consolidation eliminates every line whose
    /// company and partner are both in the group (spec §50), so intercompany sales, charges and the due-from/due-to
    /// balances they leave drop out of the group's figures.</summary>
    public Guid? IntercompanyPartnerId { get; private set; }

    private JournalEntryLine()
    {
    }

    public static JournalEntryLine Create(
        Guid accountId,
        decimal debitAmount,
        decimal creditAmount,
        string currencyCode,
        decimal exchangeRate,
        decimal baseCurrencyDebitAmount,
        decimal baseCurrencyCreditAmount,
        string? description = null,
        Guid? costCenterId = null,
        Guid? profitCenterId = null,
        Guid? companyId = null,
        Guid? branchId = null,
        Guid? departmentId = null,
        Guid? projectId = null,
        Guid? businessUnitId = null,
        Guid? employeeId = null,
        Guid? salesChannelId = null,
        Guid? regionId = null,
        Guid? contractId = null,
        Guid? customDimensionId = null,
        Guid? intercompanyPartnerId = null)
    {
        if (accountId == Guid.Empty)
            throw new ArgumentException("Account is required.", nameof(accountId));

        if (string.IsNullOrWhiteSpace(currencyCode))
            throw new ArgumentException("Currency code is required.", nameof(currencyCode));

        if (exchangeRate <= 0)
            throw new ArgumentOutOfRangeException(nameof(exchangeRate), "Exchange rate must be greater than zero.");

        if (debitAmount < 0 || creditAmount < 0)
            throw new ArgumentException("Debit/credit amounts cannot be negative.", nameof(debitAmount));

        if (debitAmount > 0 == creditAmount > 0)
            throw new ArgumentException("Exactly one of debit or credit amount must be greater than zero.", nameof(debitAmount));

        if (baseCurrencyDebitAmount > 0 != debitAmount > 0 || baseCurrencyCreditAmount > 0 != creditAmount > 0)
            throw new ArgumentException("Base-currency debit/credit sides must match the transaction-currency debit/credit sides.");

        if (intercompanyPartnerId is not null && (companyId is null || intercompanyPartnerId == companyId))
            throw new ArgumentException("An intercompany partner needs the line's own company, and must be a different company.", nameof(intercompanyPartnerId));

        return new JournalEntryLine
        {
            AccountId = accountId,
            Description = description?.Trim(),
            CurrencyCode = currencyCode.Trim().ToUpperInvariant(),
            ExchangeRate = exchangeRate,
            DebitAmount = debitAmount,
            CreditAmount = creditAmount,
            BaseCurrencyDebitAmount = baseCurrencyDebitAmount,
            BaseCurrencyCreditAmount = baseCurrencyCreditAmount,
            CostCenterId = costCenterId,
            ProfitCenterId = profitCenterId,
            CompanyId = companyId,
            BranchId = branchId,
            DepartmentId = departmentId,
            ProjectId = projectId,
            BusinessUnitId = businessUnitId,
            EmployeeId = employeeId,
            SalesChannelId = salesChannelId,
            RegionId = regionId,
            ContractId = contractId,
            CustomDimensionId = customDimensionId,
            IntercompanyPartnerId = intercompanyPartnerId
        };
    }

    internal void AssignToJournalEntry(Guid journalEntryId) => JournalEntryId = journalEntryId;
}
