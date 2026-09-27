using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetArAgingReport;

/// <summary>Spec §13 Credit Management's Aging concept: every Posted/PartiallyPaid Sales Invoice's
/// remaining <c>Balance</c>, bucketed by how many days past its due date (<c>InvoiceDate +</c> the
/// customer's own <c>PaymentTermsDays</c>) it is as of a given date -- unlike Trial Balance/Balance
/// Sheet/Income Statement/Cash Flow, this is a point-in-time snapshot, not cumulative from a fiscal
/// year start, so it takes a plain date rather than a fiscal period.</summary>
/// <param name="CompanyId">Only one group company's invoices; null for all.</param>
public sealed record GetArAgingReportQuery(DateOnly? AsOfDate, Guid? CompanyId = null) : IQuery<Result<ArAgingReportDto>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-invoices:read";
}
