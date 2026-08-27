using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Queries.GenerateGapRecommendations;

public sealed record GenerateGapRecommendationsQuery(Guid EmployeeId, Guid TargetPositionId)
    : IQuery<Result<HrReportSummaryDto>>, IRequirePermission
{
    public string PermissionCode => "hr:career-development:read";
}
