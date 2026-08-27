using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A named budget for one fiscal year (spec §51-54), holding one planned amount per
/// account (optionally further split by <see cref="CostCenter"/>) per fiscal period via
/// <see cref="Lines"/> -- the finest grain spec §51 lists (Monthly Budget), with Quarterly/Annual
/// figures derived by summing the relevant periods' lines at query time rather than stored
/// separately, the same "derive, don't store" precedent this session's other roll-up figures
/// already follow. Department/Branch/Project Budget (spec §51's other listed scopes) are not
/// modeled since those dimensions don't exist anywhere in this codebase yet (only Cost Center and
/// Profit Center do -- see <see cref="JournalEntryLine"/>'s own remarks).</summary>
public sealed class Budget : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public Guid FiscalYearId { get; private set; }

    /// <summary>Always <see cref="BudgetVersion.Original"/> this slice -- see that enum's remarks.</summary>
    public BudgetVersion Version { get; private set; }

    private readonly List<BudgetLine> _lines = [];

    public IReadOnlyCollection<BudgetLine> Lines => _lines.AsReadOnly();

    private Budget()
    {
    }

    public static Budget Create(string code, string name, Guid fiscalYearId)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Budget code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Budget name is required.", nameof(name));

        if (fiscalYearId == Guid.Empty)
            throw new ArgumentException("Fiscal year is required.", nameof(fiscalYearId));

        return new Budget
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            FiscalYearId = fiscalYearId,
            Version = BudgetVersion.Original
        };
    }

    public BudgetLine AddLine(Guid accountId, Guid? costCenterId, Guid fiscalPeriodId, decimal budgetedAmount)
    {
        var line = BudgetLine.Create(accountId, costCenterId, fiscalPeriodId, budgetedAmount);
        line.AssignToBudget(Id);
        _lines.Add(line);
        return line;
    }
}
