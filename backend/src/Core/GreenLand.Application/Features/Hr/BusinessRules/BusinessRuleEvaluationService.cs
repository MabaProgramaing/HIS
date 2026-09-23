using System.Text.Json;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Services;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Hr.BusinessRules;

public sealed class BusinessRuleEvaluationService(
    IApplicationDbContext dbContext, ILogger<BusinessRuleEvaluationService> logger) : IBusinessRuleEvaluationService
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<IReadOnlyList<BusinessRuleActionDto>> EvaluateAsync(
        string category, IReadOnlyDictionary<string, object?> context, DateOnly asOfDate, CancellationToken cancellationToken)
    {
        var candidateRules = await dbContext.BusinessRuleDefinitions.AsNoTracking()
            .Where(r => r.Category == category && r.IsActive && r.EffectiveFrom <= asOfDate && (r.EffectiveTo == null || r.EffectiveTo >= asOfDate))
            .OrderBy(r => r.Priority)
            .ToListAsync(cancellationToken);

        var actions = new List<BusinessRuleActionDto>();

        foreach (var rule in candidateRules)
        {
            if (!RuleConditionEvaluator.Evaluate(rule.ConditionJson, context))
                continue;

            var ruleActions = DeserializeActions(rule);
            actions.AddRange(ruleActions);
        }

        return actions;
    }

    /// <summary>
    /// A rule whose actions will not parse contributes nothing. That has to stay non-fatal for the same
    /// reason <see cref="RuleConditionEvaluator"/> treats an unreadable condition as "did not match" -- one
    /// bad admin edit must not break every other rule in the category. But the two cases are not alike: a
    /// condition that fails to parse declines to fire, which is the safe answer, whereas this rule <em>did</em>
    /// match and then did nothing. Silently, that reads as a rule that is configured and simply ignored, so
    /// it is logged with the rule's identity rather than only its parse error.
    /// </summary>
    private List<BusinessRuleActionDto> DeserializeActions(BusinessRuleDefinition rule)
    {
        try
        {
            return JsonSerializer.Deserialize<List<BusinessRuleActionDto>>(rule.ActionsJson, SerializerOptions) ?? [];
        }
        catch (JsonException exception)
        {
            logger.LogWarning(
                exception,
                "Business rule {RuleId} ({RuleName}, category {Category}) matched but its ActionsJson could not be "
                + "parsed, so it applied no actions",
                rule.Id, rule.Name, rule.Category);

            return [];
        }
    }
}
