using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Reports.DTOs;

namespace GreenLand.Application.Features.Hr.Reports.Queries.GetPerformanceReport;

/// <summary>
/// Performance Reports (spec §114). CycleId scopes every sub-type except <see cref="PerformanceReportType.Pip"/>
/// (a PIP has no <c>CycleId</c> -- see <see cref="Domain.Entities.Hr.PerformanceImprovementPlan"/>) --
/// the validator requires it for the other six. HighPerformerThreshold/LowPerformerThreshold are
/// caller-supplied rather than hardcoded, matching this build's "caller-supplied threshold" convention
/// already used for expiry-window days-ahead parameters.
/// </summary>
public sealed record GetPerformanceReportQuery(
    PerformanceReportType ReportType,
    Guid? CycleId = null,
    Guid? OrgUnitId = null,
    Guid? FacilityId = null,
    decimal HighPerformerThreshold = 4.0m,
    decimal LowPerformerThreshold = 2.5m,
    bool OpenPipsOnly = false,
    int PageNumber = 1,
    int PageSize = 50) : IQuery<Result<ReportResultDto>>, IRequirePermission, IFacilityScopedReportQuery
{
    public string PermissionCode => "hr:reports:read";

    public Guid? FacilityId { get; set; } = FacilityId;
}
