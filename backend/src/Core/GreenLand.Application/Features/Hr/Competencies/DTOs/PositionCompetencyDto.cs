namespace GreenLand.Application.Features.Hr.Competencies.DTOs;

public sealed record PositionCompetencyDto(
    Guid Id, Guid PositionId, Guid CompetencyId, string CompetencyName, string CompetencyType, bool IsMandatory, string RequiredLevel);
