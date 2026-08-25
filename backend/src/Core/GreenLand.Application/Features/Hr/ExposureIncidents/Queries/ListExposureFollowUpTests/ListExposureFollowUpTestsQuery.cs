using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ExposureIncidents.DTOs;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Queries.ListExposureFollowUpTests;

public sealed record ListExposureFollowUpTestsQuery(Guid ExposureIncidentId) : IQuery<Result<List<ExposureFollowUpTestDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:exposure-incidents:read";
}
