namespace GreenLand.Domain.Entities.Billing;

/// <summary>Only <see cref="Original"/> is implemented this slice -- spec §52 also lists Revised
/// Budget, Forecast, Latest Estimate, Scenario A, and Scenario B, deliberately left out rather than
/// added as enum values with no working "which version wins" or comparison logic behind them.
public enum BudgetVersion
{
    Original
}
