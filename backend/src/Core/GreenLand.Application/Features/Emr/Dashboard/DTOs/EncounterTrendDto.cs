namespace GreenLand.Application.Features.Emr.Dashboard.DTOs;

public sealed record EncounterTrendPointDto(DateOnly Date, int Count);

public sealed record EncounterTrendDto(IReadOnlyList<EncounterTrendPointDto> Points);
