using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Budgets.DTOs;

namespace GreenLand.Application.Features.Billing.Budgets.Queries.GetBudgetVsActual;

/// <summary>Compares budgeted-to-date against actual-to-date, per account (optionally per cost
/// center) -- both figures cumulative from the budget's fiscal-year start through
/// <paramref name="FiscalPeriodId"/>, the same convention every other Financial Statement in this
/// system already uses (spec §53's own example figure, "IT Budget $100,000", reads as an
/// annual/to-date total, not a single month). "Period Comparison" (spec §53) is satisfied by
/// calling this query again with a different period, not a dedicated side-by-side response shape;
/// "Drill Down" is satisfied by this already being one row per account/cost-center rather than one
/// aggregate total.</summary>
public sealed record GetBudgetVsActualQuery(Guid BudgetId, Guid FiscalPeriodId) : IQuery<Result<IReadOnlyList<BudgetVsActualLineDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:budgets:read";
}
