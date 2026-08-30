using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkforceCosting.DTOs;

namespace GreenLand.Application.Features.Hr.WorkforceCosting.Queries.GetWorkforceCostingReport;

public sealed record GetWorkforceCostingReportQuery(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    Guid? FacilityId = null,
    Guid? OrgUnitId = null,
    Guid? CostCenterId = null) : IQuery<Result<WorkforceCostingReportDto>>, IRequirePermission, IFacilityScopedReportQuery
{
    public string PermissionCode => "hr:workforce-costing:read";

    public Guid? FacilityId { get; set; } = FacilityId;
}
