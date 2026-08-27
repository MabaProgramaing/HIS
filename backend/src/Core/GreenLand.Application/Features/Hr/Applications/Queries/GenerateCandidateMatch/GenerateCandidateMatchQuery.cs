using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;

namespace GreenLand.Application.Features.Hr.Applications.Queries.GenerateCandidateMatch;

public sealed record GenerateCandidateMatchQuery(Guid ApplicationId) : IQuery<Result<HrReportSummaryDto>>, IRequirePermission
{
    public string PermissionCode => "hr:applications:read";
}
