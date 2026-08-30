namespace GreenLand.Application.Features.Hr.EndOfServicePolicies.DTOs;

public sealed record EndOfServicePolicyDto(
    Guid Id,
    Guid? FacilityId,
    string? FacilityName,
    decimal DaysPerYear,
    DateOnly EffectiveFrom,
    bool IsActive,
    DateTimeOffset CreatedAt);
