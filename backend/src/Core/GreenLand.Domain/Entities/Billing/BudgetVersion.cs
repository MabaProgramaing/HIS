namespace GreenLand.Domain.Entities.Billing;

/// <summary>Which stage of the plan a budget is (spec §52).</summary>
public enum BudgetVersion
{
    /// <summary>The plan as first approved. Fixed once a revision exists: it stays as the record of what was agreed.</summary>
    Original,

    /// <summary>A change to the plan that replaces the budget it revises for control and reporting.</summary>
    Revised,

    /// <summary>An estimate of where the year will end up. Informational: never controls spending.</summary>
    Forecast,
}
