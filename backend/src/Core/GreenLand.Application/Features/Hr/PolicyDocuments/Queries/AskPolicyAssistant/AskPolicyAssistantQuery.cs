using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;

namespace GreenLand.Application.Features.Hr.PolicyDocuments.Queries.AskPolicyAssistant;

public sealed record AskPolicyAssistantQuery(string Question) : IQuery<Result<HrReportSummaryDto>>, IRequirePermission
{
    public string PermissionCode => "hr:policy-documents:read";
}
