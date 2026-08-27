using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Reports.DTOs;

namespace GreenLand.Application.Features.Hr.Reports.Queries.GetPayrollReport;

public sealed record GetPayrollReportQuery(
    PayrollReportType ReportType,
    Guid PayrollRunId,
    Guid? CostCenterId = null,
    int PageNumber = 1,
    int PageSize = 50) : IQuery<Result<ReportResultDto>>, IRequirePermission
{
    public string PermissionCode => "hr:reports:read";
}
