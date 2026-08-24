using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Competencies.DTOs;

namespace GreenLand.Application.Features.Hr.Competencies.Queries.ListCompetencyAssessments;

public sealed record ListCompetencyAssessmentsQuery(Guid EmployeeId, Guid? CompetencyId = null) : IQuery<Result<List<CompetencyAssessmentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:competencies:read";
}
