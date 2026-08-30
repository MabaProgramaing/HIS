namespace GreenLand.Application.Features.Hr.SchedulingPolicies.DTOs;

public sealed record SchedulingPolicyDto(
    Guid Id,
    Guid? FacilityId,
    string? FacilityName,
    decimal MinimumRestHours,
    int MaxConsecutiveDays,
    DateOnly EffectiveFrom,
    bool IsActive,
    DateTimeOffset CreatedAt);
