using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Competencies.DTOs;

namespace GreenLand.Application.Features.Hr.Competencies.Queries.ListPositionCompetencies;

public sealed record ListPositionCompetenciesQuery(Guid PositionId) : IQuery<Result<List<PositionCompetencyDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:competencies:read";
}
