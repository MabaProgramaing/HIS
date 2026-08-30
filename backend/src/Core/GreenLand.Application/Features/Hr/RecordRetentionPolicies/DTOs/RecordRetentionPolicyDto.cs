using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.RecordRetentionPolicies.DTOs;

public sealed record RecordRetentionPolicyDto(
    Guid Id,
    RecordRetentionCategory Category,
    Guid? FacilityId,
    string? FacilityName,
    int RetentionYears,
    DateOnly EffectiveFrom,
    bool IsActive,
    DateTimeOffset CreatedAt);
