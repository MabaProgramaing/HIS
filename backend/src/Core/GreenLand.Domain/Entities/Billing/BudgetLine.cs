using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One account's (optionally cost-center-, department-, branch- and/or project-scoped)
/// planned amount for one fiscal period within a <see cref="Budget"/> (spec §51 -- Department/Branch/
/// Project Budget, the spec's other listed scopes, now that those dimensions exist -- see
/// <see cref="JournalEntryLine"/>'s own remarks). <see cref="BudgetedAmount"/> is always a positive
/// planned-activity magnitude in that account's own normal-balance direction, the same convention
/// <c>GetBudgetVsActualQueryHandler</c> uses to make it directly comparable to actual GL activity --
/// not a signed debit/credit the way a <see cref="JournalEntryLine"/> is.</summary>
public sealed class BudgetLine : AuditableEntity
{
    public Guid BudgetId { get; private set; }

    public Guid AccountId { get; private set; }

    public Guid? CostCenterId { get; private set; }

    public Guid? DepartmentId { get; private set; }

    public Guid? BranchId { get; private set; }

    public Guid? ProjectId { get; private set; }

    public Guid FiscalPeriodId { get; private set; }

    public decimal BudgetedAmount { get; private set; }

    private BudgetLine()
    {
    }

    internal static BudgetLine Create(
        Guid accountId, Guid? costCenterId, Guid fiscalPeriodId, decimal budgetedAmount,
        Guid? departmentId = null, Guid? branchId = null, Guid? projectId = null)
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
            DepartmentId = departmentId,
            BranchId = branchId,
            ProjectId = projectId,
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
