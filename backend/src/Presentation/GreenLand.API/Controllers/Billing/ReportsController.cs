using GreenLand.API.Extensions;
using GreenLand.Application.Features.Billing.Reports.Queries.GetAccountActivity;
using GreenLand.Application.Features.Billing.Reports.Queries.GetApAgingReport;
using GreenLand.Application.Features.Billing.Reports.Queries.GetApReconciliation;
using GreenLand.Application.Features.Billing.Reports.Queries.GetArAgingReport;
using GreenLand.Application.Features.Billing.Reports.Queries.GetArReconciliation;
using GreenLand.Application.Features.Billing.Reports.Queries.GetBalanceSheet;
using GreenLand.Application.Features.Billing.Reports.Queries.GetCashFlowStatement;
using GreenLand.Application.Features.Billing.Reports.Queries.GetCashForecast;
using GreenLand.Application.Features.Billing.Reports.Queries.GetFixedAssetReconciliation;
using GreenLand.Application.Features.Billing.Reports.Queries.GetIncomeStatement;
using GreenLand.Application.Features.Billing.Reports.Queries.GetReconciliationCenter;
using GreenLand.Application.Features.Billing.Reports.Queries.GetStatementOfChangesInEquity;
using GreenLand.Application.Features.Billing.Reports.Queries.GetTrialBalance;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Financial Statements (spec §6) and Aging (spec §13) -- read-only reports built from the General
/// Ledger and AR/AP. Trial Balance, Balance Sheet, and Income Statement are all the same underlying
/// cumulative-since-fiscal-year-start account activity, just filtered/resigned differently; Cash
/// Flow Statement classifies the same activity by which entries also moved cash. AR/AP Aging are
/// point-in-time snapshots instead, bucketed by days past each invoice's due date. Statement of
/// Changes in Equity, Retained Earnings, and comparative/period-over-period reports are not built
/// yet.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/reports")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class ReportsController(ISender sender) : ControllerBase
{
    /// <summary>Cumulative debit/credit totals per account from the start of the fiscal year through
    /// the given period, for every account with any Posted/Reversed activity.</summary>
    [HttpGet("trial-balance")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> TrialBalance([FromQuery] Guid fiscalPeriodId, [FromQuery] Guid? companyId, [FromQuery] string? reportingCurrencyCode, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetTrialBalanceQuery(fiscalPeriodId, companyId, reportingCurrencyCode), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Assets/Liabilities/Equity, cumulative from fiscal-year start through the given
    /// period, each account's balance shown on its own natural (positive-when-healthy) side.</summary>
    [HttpGet("balance-sheet")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> BalanceSheet([FromQuery] Guid fiscalPeriodId, [FromQuery] Guid? companyId, [FromQuery] string? reportingCurrencyCode, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetBalanceSheetQuery(fiscalPeriodId, companyId, reportingCurrencyCode), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Revenue/Expenses and Net Income, cumulative from fiscal-year start through the
    /// given period.</summary>
    [HttpGet("income-statement")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> IncomeStatement([FromQuery] Guid fiscalPeriodId, [FromQuery] Guid? companyId, [FromQuery] string? reportingCurrencyCode, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetIncomeStatementQuery(fiscalPeriodId, companyId, reportingCurrencyCode), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Direct-method cash flow, cumulative from fiscal-year start through the given period:
    /// every non-cash account touched by an entry that also moved cash, classified into Operating/
    /// Investing/Financing (or Uncategorized).</summary>
    [HttpGet("cash-flow-statement")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> CashFlowStatement([FromQuery] Guid fiscalPeriodId, [FromQuery] Guid? companyId, [FromQuery] string? reportingCurrencyCode, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCashFlowStatementQuery(fiscalPeriodId, companyId, reportingCurrencyCode), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Spec §75/§151 drill-down: every Posted/Reversed Journal Entry line for one account within a
    /// date range, each naming the source document that posted it (a Sales Invoice, a Customer Payment, ...)
    /// when it did not originate as a hand-keyed journal entry -- the step between a financial statement's
    /// account row and the document that caused it.</summary>
    [HttpGet("account-activity")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> AccountActivity(
        [FromQuery] Guid accountId, [FromQuery] DateOnly from, [FromQuery] DateOnly to,
        [FromQuery] Guid? companyId, [FromQuery] Guid? branchId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetAccountActivityQuery(accountId, from, to, companyId, branchId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Every Posted/PartiallyPaid Sales Invoice's remaining balance, bucketed by days past
    /// due as of the given date (defaults to today). A snapshot, not tied to a fiscal period.</summary>
    [HttpGet("ar-aging")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ArAging([FromQuery] DateOnly? asOfDate, [FromQuery] Guid? companyId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetArAgingReportQuery(asOfDate, companyId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Mirrors <see cref="ArAging"/> for the AP side.</summary>
    [HttpGet("ap-aging")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ApAging([FromQuery] DateOnly? asOfDate, [FromQuery] Guid? companyId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetApAgingReportQuery(asOfDate, companyId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Spec §88 Subledger to GL Reconciliation: for each Accounts Receivable account, the
    /// AR subledger's total (every outstanding Sales Invoice balance) vs. that account's own
    /// cumulative GL balance, both as of right now.</summary>
    [HttpGet("ar-reconciliation")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ArReconciliation(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetArReconciliationQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Mirrors <see cref="ArReconciliation"/> for the AP side.</summary>
    [HttpGet("ap-reconciliation")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ApReconciliation(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetApReconciliationQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Mirrors <see cref="ArReconciliation"/> for Fixed Assets: the register's own total
    /// (acquisition cost, and separately accumulated depreciation plus impairment) vs. each account's
    /// own cumulative GL balance.</summary>
    [HttpGet("fixed-asset-reconciliation")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> FixedAssetReconciliation(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetFixedAssetReconciliationQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Spec §115 Financial Reconciliation Center: AR, AP, Tax, and Fixed Asset reconciliation
    /// plus the global Bank unreconciled figure, combined into one dashboard call.</summary>
    [HttpGet("reconciliation-center")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ReconciliationCenter(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetReconciliationCenterQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Each Equity account's own cumulative GL activity for the period, plus Net Income
    /// shown separately since this system has no period-end closing to move it into Equity yet.</summary>
    [HttpGet("statement-of-changes-in-equity")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> StatementOfChangesInEquity([FromQuery] Guid fiscalPeriodId, [FromQuery] Guid? companyId, [FromQuery] string? reportingCurrencyCode, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetStatementOfChangesInEquityQuery(fiscalPeriodId, companyId, reportingCurrencyCode), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Spec §32 Treasury: current cash position (summed bank account book balances), each
    /// bank account's own position, and a forward-looking forecast bucketing every open Sales/
    /// Purchase Invoice balance by days until due -- the mirror of AR/AP Aging's own backward-looking
    /// overdue buckets. A snapshot as of the given date (defaults to today), not tied to a fiscal
    /// period.</summary>
    [HttpGet("cash-forecast")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> CashForecast([FromQuery] DateOnly? asOfDate, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCashForecastQuery(asOfDate), cancellationToken);
        return result.ToActionResult(this);
    }
}
