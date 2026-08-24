using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PreEmployment.DTOs;

namespace GreenLand.Application.Features.Hr.PreEmployment.Queries.ListPreEmploymentChecks;

public sealed record ListPreEmploymentChecksQuery(Guid ApplicationId) : IQuery<Result<List<PreEmploymentCheckDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:preemployment:read";
}
