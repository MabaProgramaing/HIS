using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Reports.DTOs;

namespace GreenLand.Application.Features.Hr.Reports.Queries.GetLeaveReport;

public sealed record GetLeaveReportQuery(
    LeaveReportType ReportType,
    int PolicyYear,
    Guid? OrgUnitId = null,
    Guid? FacilityId = null,
    DateOnly? PeriodStart = null,
    DateOnly? PeriodEnd = null,
    int DaysAhead = 90,
    int PageNumber = 1,
    int PageSize = 50) : IQuery<Result<ReportResultDto>>, IRequirePermission, IFacilityScopedReportQuery
{
    public string PermissionCode => "hr:reports:read";

    public Guid? FacilityId { get; set; } = FacilityId;
}
