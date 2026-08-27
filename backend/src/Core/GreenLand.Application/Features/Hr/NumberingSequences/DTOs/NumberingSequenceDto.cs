using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.NumberingSequences.DTOs;

public sealed record NumberingSequenceDto(
    Guid Id,
    Guid? FacilityId,
    string? FacilityName,
    NumberingSequenceType SequenceType,
    string Prefix,
    int NextValue,
    int Padding,
    bool IsActive,
    DateTimeOffset CreatedAt);
