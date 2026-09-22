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

    /// <summary>The budget this one was made from: the one a revision replaces, or the one a forecast is an estimate against.</summary>
    public Guid? SourceBudgetId { get; private set; }

    /// <summary>An original is the record of what was approved; only revisions and forecasts have their lines changed.</summary>
    public bool LinesAreEditable => Version != BudgetVersion.Original;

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

    /// <summary>
    /// Makes a new budget from <paramref name="source"/>, copying every line so the revision or forecast starts from the plan it is
    /// changing and only the differences need editing. A revision replaces its source; a forecast does not.
    /// </summary>
    public static Budget CreateVersion(string code, string name, Budget source, BudgetVersion version)
    {
        ArgumentNullException.ThrowIfNull(source);

        if (version == BudgetVersion.Original)
            throw new ArgumentException("A new version is a revision or a forecast, not another original.", nameof(version));

        if (source.Version == BudgetVersion.Forecast)
            throw new InvalidOperationException("A forecast cannot be the basis of another budget.");

        var budget = Create(code, name, source.FiscalYearId);
        budget.Version = version;
        budget.SourceBudgetId = source.Id;

        foreach (var line in source.Lines)
            budget.AddLine(line.AccountId, line.CostCenterId, line.FiscalPeriodId, line.BudgetedAmount);

        return budget;
    }

    public void EnsureLinesEditable()
    {
        if (!LinesAreEditable)
            throw new InvalidOperationException("An original budget is fixed once approved; make a revision to change it.");
    }

    public void SetLineAmount(Guid lineId, decimal budgetedAmount)
    {
        EnsureLinesEditable();

        var line = _lines.FirstOrDefault(l => l.Id == lineId)
            ?? throw new InvalidOperationException("The budget has no such line.");

        line.SetAmount(budgetedAmount);
    }

    public BudgetLine AddLine(Guid accountId, Guid? costCenterId, Guid fiscalPeriodId, decimal budgetedAmount)
    {
        var line = BudgetLine.Create(accountId, costCenterId, fiscalPeriodId, budgetedAmount);
        line.AssignToBudget(Id);
        _lines.Add(line);
        return line;
    }
}
