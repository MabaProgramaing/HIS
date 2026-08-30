using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Reports.DTOs;

namespace GreenLand.Application.Features.Hr.Reports.Queries.GetAttendanceReport;

public sealed record GetAttendanceReportQuery(
    AttendanceReportType ReportType,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    Guid? OrgUnitId = null,
    Guid? FacilityId = null,
    int PageNumber = 1,
    int PageSize = 50) : IQuery<Result<ReportResultDto>>, IRequirePermission, IFacilityScopedReportQuery
{
    public string PermissionCode => "hr:reports:read";

    public Guid? FacilityId { get; set; } = FacilityId;
}
