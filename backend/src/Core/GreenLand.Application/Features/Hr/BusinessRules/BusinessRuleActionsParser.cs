using System.Text.Json;

namespace GreenLand.Application.Features.Hr.BusinessRules;

/// <summary>
/// The one reader of a <see cref="GreenLand.Domain.Entities.Hr.BusinessRuleDefinition.ActionsJson"/> payload
/// (HIS-163), shared by the save path that must refuse what cannot be used and the evaluation path that has
/// to survive whatever is already stored.
///
/// <para>
/// <b>Why sharing it is the point.</b> An administrator types this JSON. Before this, the writer checked only
/// that the string was non-empty and the reader deserialized it with a <c>catch</c>, so <em>the writer
/// accepted payloads the reader could not use</em> — and the difference showed up as a rule that matched and
/// then did nothing at all. The two questions are now answered by the same code, so they cannot drift.
/// </para>
///
/// <para>
/// The checks go past well-formedness because well-formedness is not the interesting failure.
/// <c>[{"action":"Warn"}]</c> is valid JSON and deserializes happily into an action whose
/// <see cref="BusinessRuleActionDto.ActionType"/> is <c>null</c> — the property is spelled wrong, the record's
/// non-nullable strings do not stop it, and the result is an action that no consumer will ever match. That is
/// the same silent nothing as a parse failure, so it is refused the same way.
/// </para>
/// </summary>
public static class BusinessRuleActionsParser
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>
    /// Reads the payload, or explains why it cannot be used. On failure <paramref name="actions"/> is empty
    /// rather than null, so a caller that has chosen to carry on contributes nothing instead of throwing.
    /// </summary>
    public static bool TryParse(string? actionsJson, out List<BusinessRuleActionDto> actions, out string? error)
    {
        actions = [];
        error = null;

        if (string.IsNullOrWhiteSpace(actionsJson))
        {
            error = "The actions payload is empty, so the rule would do nothing when it matched.";
            return false;
        }

        List<BusinessRuleActionDto>? parsed;

        try
        {
            parsed = JsonSerializer.Deserialize<List<BusinessRuleActionDto>>(actionsJson, SerializerOptions);
        }
        catch (JsonException exception)
        {
            error = $"The actions payload is not a well-formed JSON array of actions: {exception.Message}";
            return false;
        }

        if (parsed is null || parsed.Count == 0)
        {
            error = "The actions payload contains no actions, so the rule would do nothing when it matched.";
            return false;
        }

        for (var index = 0; index < parsed.Count; index++)
        {
            var action = parsed[index];

            // Deliberately checked for null as well as blank: these are non-nullable record properties, and
            // a payload that simply omits or misspells the property leaves them null all the same.
            if (string.IsNullOrWhiteSpace(action?.ActionType))
            {
                error = $"actions[{index}]: 'actionType' is missing or empty, so no consumer could match it.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(action.Value))
            {
                error = $"actions[{index}] ('{action.ActionType}'): 'value' is missing or empty.";
                return false;
            }
        }

        actions = parsed;

        return true;
    }
}
