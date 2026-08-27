namespace GreenLand.Application.Features.Hr.BusinessRules;

/// <summary>One entry of a <see cref="GreenLand.Domain.Entities.Hr.BusinessRuleDefinition.ActionsJson"/> array
/// (<c>[{ "actionType": "...", "value": "..." }]</c>) once deserialized.</summary>
public sealed record BusinessRuleActionDto(string ActionType, string Value);
