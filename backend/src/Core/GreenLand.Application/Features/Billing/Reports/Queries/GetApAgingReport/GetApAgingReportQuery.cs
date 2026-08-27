using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetApAgingReport;

/// <summary>Mirrors <c>GetArAgingReportQuery</c> for the AP side -- every Posted/PartiallyPaid
/// Purchase Invoice's remaining balance owed to a supplier, bucketed by days past due.</summary>
public sealed record GetApAgingReportQuery(DateOnly? AsOfDate) : IQuery<Result<ApAgingReportDto>>, IRequirePermission
{
    public string PermissionCode => "billing:purchase-invoices:read";
}
