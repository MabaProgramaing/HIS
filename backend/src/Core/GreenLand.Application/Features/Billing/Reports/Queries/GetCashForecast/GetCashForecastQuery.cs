using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetCashForecast;

/// <summary>Spec §32 Treasury's own bullet list (Cash Position, Bank Position, Liquidity, Incoming/
/// Outgoing Cash, Future Obligations, Cash Forecasting, Scheduled Payments/Receipts) covered in one
/// report: current cash position (summed bank account book balances, the same GL-derived balance
/// <c>GetBankReconciliationQueryHandler</c> already computes), each bank account's own position, and
/// a forward-looking forecast bucketing every open Sales/Purchase Invoice balance by days until its
/// own due date -- the exact mirror of AR/AP Aging's own backward-looking overdue buckets. A point-
/// in-time snapshot, not cumulative from a fiscal year start, so it takes a plain date rather than a
/// fiscal period, the same reasoning AR/AP Aging and AR/AP Reconciliation already follow.</summary>
public sealed record GetCashForecastQuery(DateOnly? AsOfDate) : IQuery<Result<CashForecastDto>>, IRequirePermission
{
    public string PermissionCode => "billing:bank-accounts:read";
}
