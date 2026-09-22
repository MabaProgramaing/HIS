using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One account's (optionally cost-center-scoped) planned amount for one fiscal period
/// within a <see cref="Budget"/> (spec §51). <see cref="BudgetedAmount"/> is always a positive
/// planned-activity magnitude in that account's own normal-balance direction, the same convention
/// <c>GetBudgetVsActualQueryHandler</c> uses to make it directly comparable to actual GL activity --
/// not a signed debit/credit the way a <see cref="JournalEntryLine"/> is.</summary>
public sealed class BudgetLine : AuditableEntity
{
    public Guid BudgetId { get; private set; }

    public Guid AccountId { get; private set; }

    public Guid? CostCenterId { get; private set; }

    public Guid FiscalPeriodId { get; private set; }

    public decimal BudgetedAmount { get; private set; }

    private BudgetLine()
    {
    }

    internal static BudgetLine Create(Guid accountId, Guid? costCenterId, Guid fiscalPeriodId, decimal budgetedAmount)
    {
        if (accountId == Guid.Empty)
            throw new ArgumentException("Account is required.", nameof(accountId));

        if (fiscalPeriodId == Guid.Empty)
            throw new ArgumentException("Fiscal period is required.", nameof(fiscalPeriodId));

        if (budgetedAmount <= 0)
            throw new ArgumentOutOfRangeException(nameof(budgetedAmount), "Budgeted amount must be positive.");

        return new BudgetLine
        {
            AccountId = accountId,
            CostCenterId = costCenterId,
            FiscalPeriodId = fiscalPeriodId,
            BudgetedAmount = budgetedAmount
        };
    }

    internal void AssignToBudget(Guid budgetId) => BudgetId = budgetId;

    internal void SetAmount(decimal budgetedAmount)
    {
        if (budgetedAmount <= 0)
            throw new ArgumentOutOfRangeException(nameof(budgetedAmount), "Budgeted amount must be positive.");

        BudgetedAmount = budgetedAmount;
    }
}
