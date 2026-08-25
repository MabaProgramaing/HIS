using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.StaffingStandards.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.StaffingStandards.Queries.ListStaffingStandards;

public sealed record ListStaffingStandardsQuery(
    Guid? OrgUnitId = null,
    Guid? JobId = null,
    WorkloadMetricType? MetricType = null,
    bool IncludeInactive = false,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<StaffingStandardDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:staffing:read";
}
