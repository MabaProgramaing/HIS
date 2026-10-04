using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetApAgingReport;

/// <summary>Mirrors <c>GetArAgingReportQuery</c> for the AP side -- every Posted/PartiallyPaid
/// Purchase Invoice's remaining balance owed to a supplier, bucketed by days past due.</summary>
/// <param name="CompanyId">Only one group company's invoices; null for all.</param>
public sealed record GetApAgingReportQuery(DateOnly? AsOfDate, Guid? CompanyId = null) : IQuery<Result<ApAgingReportDto>>, IRequirePermission
{
    public string PermissionCode => "billing:purchase-invoices:read";
}
