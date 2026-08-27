namespace GreenLand.Application.Features.Hr.BusinessRules.DTOs;

public sealed record BusinessRuleDefinitionDto(
    Guid Id, string Key, string Name, string Category, string ConditionJson, string ActionsJson,
    int Priority, DateOnly EffectiveFrom, DateOnly? EffectiveTo, bool IsActive, int Version, DateTimeOffset CreatedAt);
