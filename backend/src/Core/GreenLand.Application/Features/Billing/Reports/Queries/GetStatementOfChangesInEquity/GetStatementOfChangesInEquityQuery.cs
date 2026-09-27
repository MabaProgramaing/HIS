using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetStatementOfChangesInEquity;

/// <summary>Spec §6 Financial Statements. Cumulative from fiscal-year start through the given
/// period, same scope as Trial Balance/Balance Sheet/Income Statement. <see cref="Domain.Entities.Billing.Account.Type"/>
/// Equity accounts' own cumulative GL activity is shown per account (the same figure the Balance
/// Sheet's Equity section already shows); Net Income for the period is shown separately rather than
/// inside one of them, since this system has no period-end closing to actually move it there yet
/// (spec §116-119) -- the same documented gap Balance Sheet already carries.</summary>
/// <param name="CompanyId">One group company's own statement (spec §47); null for all companies together.</param>
/// <param name="ReportingCurrencyCode">Also translate the equity totals into this currency (spec §44); defaults to
/// the filtered company's own configured reporting currency when left null.</param>
public sealed record GetStatementOfChangesInEquityQuery(Guid FiscalPeriodId, Guid? CompanyId = null, string? ReportingCurrencyCode = null)
    : IQuery<Result<StatementOfChangesInEquityDto>>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:read";
}
