using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.JobGrades.DTOs;

namespace GreenLand.Application.Features.Hr.JobGrades.Queries.ListJobGrades;

public sealed record ListJobGradesQuery(bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<JobGradeDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:job-grades:read";
}
