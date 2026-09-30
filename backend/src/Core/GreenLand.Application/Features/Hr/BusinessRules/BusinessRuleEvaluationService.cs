using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Services;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Hr.BusinessRules;

public sealed class BusinessRuleEvaluationService(
    IApplicationDbContext dbContext, ILogger<BusinessRuleEvaluationService> logger) : IBusinessRuleEvaluationService
{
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
            var matched = RuleConditionEvaluator.Evaluate(rule.ConditionJson, context, out var conditionProblem);

            // A condition the evaluator cannot use is now audible (HIS-163). The save path refuses these, so
            // reaching here means a row that predates that gate, a restore, or a direct database edit -- and
            // the symptom without this line is a rule that is listed, active, in date, and never fires, with
            // nothing anywhere saying why. Logged whether or not it matched, because the reason it did not
            // match is exactly the thing worth knowing.
            if (conditionProblem is not null)
            {
                logger.LogWarning(
                    "Business rule {RuleId} ({RuleName}, category {Category}) has a condition this evaluator "
                    + "cannot use, so its result cannot be trusted as configured intent: {Problem}",
                    rule.Id, rule.Name, rule.Category, conditionProblem);
            }

            if (!matched)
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
        // Read by the same parser the save path uses (HIS-163), so "the writer accepted it" and "the reader
        // can use it" are one statement rather than two that drift. The parser's reach is wider than the
        // JsonException this used to catch: an actions array whose entries are well-formed JSON but name no
        // actionType deserializes without complaint into actions no consumer will ever match, which is the
        // same silent nothing by a different route.
        if (BusinessRuleActionsParser.TryParse(rule.ActionsJson, out var actions, out var error))
            return actions;

        logger.LogWarning(
            "Business rule {RuleId} ({RuleName}, category {Category}) matched but its ActionsJson could not be "
            + "used, so it applied no actions: {Problem}",
            rule.Id, rule.Name, rule.Category, error);

        return [];
    }
}
