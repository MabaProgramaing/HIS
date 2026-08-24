using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Competencies.DTOs;

namespace GreenLand.Application.Features.Hr.Competencies.Queries.ListCompetencies;

public sealed record ListCompetenciesQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<CompetencyDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:competencies:read";
}
