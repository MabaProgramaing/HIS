using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Competencies.DTOs;

namespace GreenLand.Application.Features.Hr.Competencies.Queries.GetEmployeeCompetencies;

public sealed record GetEmployeeCompetenciesQuery(Guid EmployeeId) : IQuery<Result<List<EmployeeCompetencyDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:competencies:read";
}
