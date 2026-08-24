using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Interviews.DTOs;

namespace GreenLand.Application.Features.Hr.Interviews.Queries.ListInterviewsByApplication;

public sealed record ListInterviewsByApplicationQuery(Guid ApplicationId) : IQuery<Result<List<InterviewDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:interviews:read";
}
