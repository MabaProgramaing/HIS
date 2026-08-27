using System.Text.Json;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Services;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.BusinessRules;

public sealed class BusinessRuleEvaluationService(IApplicationDbContext dbContext) : IBusinessRuleEvaluationService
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

            var ruleActions = DeserializeActions(rule.ActionsJson);
            actions.AddRange(ruleActions);
        }

        return actions;
    }

    private static List<BusinessRuleActionDto> DeserializeActions(string actionsJson)
    {
        try
        {
            return JsonSerializer.Deserialize<List<BusinessRuleActionDto>>(actionsJson, SerializerOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
