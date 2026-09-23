using System.Text.Json;
using System.Text.Json.Serialization;

namespace GreenLand.Application.Common.Services;

/// <summary>
/// The one condition-tree evaluator both engines from spec §100/§101 share: a workflow step's
/// <c>ConditionJson</c> (skip/auto-approve/auto-reject) and a <c>BusinessRuleDefinition.ConditionJson</c>
/// (fire/don't-fire) are the exact same JSON shape, evaluated the same way -- this codebase deliberately
/// does not build two condition systems. A node is either a group (<see cref="ConditionNode.Op"/> "AND"/"OR"
/// over <see cref="ConditionNode.Conditions"/>) or a leaf (<see cref="ConditionNode.Field"/> looked up in the
/// caller's context dictionary, compared to <see cref="ConditionNode.Value"/> via <see cref="ConditionNode.Operator"/>).
/// Malformed/unparseable JSON never throws -- a condition that can't be understood is treated as "did not
/// match" so a bad admin edit can't crash a running workflow or silently fire a business rule.
///
/// <para>
/// <b>That non-fatal fallback was also silent, which is a different problem (HIS-163).</b> An administrator
/// types this JSON. A condition that will not parse, or that parses into something this evaluator can never
/// match, therefore switched a configured rule off <em>for ever</em> and said so nowhere: the rule is listed,
/// active, in date, and simply never fires. So the same parser now answers two more questions —
/// <see cref="TryValidate"/> for the writer, which lets the save path refuse what the reader cannot use, and
/// the <c>problem</c> out-parameter of <see cref="Evaluate(string?, IReadOnlyDictionary{string, object?},
/// out string?)"/> for the reader, which lets a caller that knows the rule's identity report a row saved
/// before that gate existed, restored from a backup, or edited directly in the database.
/// </para>
///
/// <para>
/// <b>Validation lives here, beside the evaluation it describes, and nowhere else.</b> A validator written
/// separately would be a second opinion about the same JSON, and the two would drift — which is the whole
/// failure this fixes, one level up.
/// </para>
/// </summary>
public static class RuleConditionEvaluator
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>
    /// The leaf operators <see cref="EvaluateLeaf"/> understands. <b>Matching is case-sensitive</b> — its
    /// <c>switch</c> is over string literals — so <c>"equals"</c> is not <c>"Equals"</c> and would never
    /// match anything, which is exactly the kind of typo this set exists to refuse at the boundary.
    /// </summary>
    public static readonly IReadOnlySet<string> SupportedOperators = new HashSet<string>(StringComparer.Ordinal)
    {
        "Equals", "NotEquals", "Contains", "In",
        "GreaterThan", "GreaterThanOrEqual", "LessThan", "LessThanOrEqual"
    };

    /// <summary>The group operators <see cref="EvaluateNode"/> understands, case-insensitively.</summary>
    private static readonly string[] SupportedGroupOperators = ["AND", "OR"];

    public static bool Evaluate(string? conditionJson, IReadOnlyDictionary<string, object?> context) =>
        Evaluate(conditionJson, context, out _);

    /// <summary>
    /// Evaluates the condition and, separately, reports anything about it that means the answer cannot be
    /// trusted as the administrator's intent.
    ///
    /// <para>
    /// <b>The returned answer is exactly what the single-argument overload has always returned</b>, including
    /// for a condition <paramref name="problem"/> describes. That is deliberate: this method is read on every
    /// evaluation of every active rule, and changing what an existing stored rule decides — turning one off,
    /// or on — is not a thing a logging change may do. The boundary refuses new bad conditions; this only
    /// makes the old ones audible.
    /// </para>
    /// </summary>
    public static bool Evaluate(
        string? conditionJson, IReadOnlyDictionary<string, object?> context, out string? problem)
    {
        if (!TryDeserialize(conditionJson, out var root, out problem))
            return false;

        if (root is null)
        {
            problem = EmptyConditionProblem;
            return false;
        }

        problem = FindStructuralProblem(root, "condition");

        return EvaluateNode(root, context);
    }

    /// <summary>
    /// Answers whether a condition an administrator typed is one this evaluator can actually use, with a
    /// message naming what is wrong. For the save path: a condition the reader cannot use must not be
    /// storable, because a stored one fails silently and for ever.
    /// </summary>
    public static bool TryValidate(string? conditionJson, out string? error)
    {
        if (!TryDeserialize(conditionJson, out var root, out error))
            return false;

        if (root is null)
        {
            error = EmptyConditionProblem;
            return false;
        }

        error = FindStructuralProblem(root, "condition");

        return error is null;
    }

    private const string EmptyConditionProblem =
        "The condition is empty, so the rule could never fire.";

    private static bool TryDeserialize(string? conditionJson, out ConditionNode? root, out string? error)
    {
        root = null;
        error = null;

        if (string.IsNullOrWhiteSpace(conditionJson))
        {
            error = EmptyConditionProblem;
            return false;
        }

        try
        {
            root = JsonSerializer.Deserialize<ConditionNode>(conditionJson, SerializerOptions);
            return true;
        }
        catch (JsonException exception)
        {
            error = $"The condition is not well-formed JSON: {exception.Message}";
            return false;
        }
    }

    /// <summary>
    /// Walks the parsed tree looking for shapes this evaluator answers <c>false</c> to whatever the context
    /// contains — or, in two cases, answers <c>true</c> to everything. <b>Every check below mirrors a decision
    /// made further down this same file</b>, which is the only reason the two cannot disagree:
    /// an unknown leaf operator falls through <see cref="EvaluateLeaf"/>'s <c>default</c>; a missing field or
    /// operator is <see cref="EvaluateNode"/>'s early <c>false</c>; an unknown group operator is silently
    /// treated as AND; and an empty AND group is vacuously <em>true</em>, so a rule carrying one fires for
    /// everybody, which is the more dangerous of the two failures.
    /// </summary>
    private static string? FindStructuralProblem(ConditionNode node, string path)
    {
        var isGroup = !string.IsNullOrWhiteSpace(node.Op);
        var isLeaf = !string.IsNullOrWhiteSpace(node.Field);

        if (isGroup && isLeaf)
        {
            return $"{path}: this node has both 'op' and 'field'. It is evaluated as a group and its field is "
                + "ignored -- put the leaf inside the group's 'conditions' instead.";
        }

        if (isGroup)
        {
            if (!SupportedGroupOperators.Contains(node.Op!.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                return $"{path}: '{node.Op}' is not a supported group operator. Use 'AND' or 'OR' -- anything "
                    + "else is evaluated as AND, which is not what it says.";
            }

            if (node.Conditions is null || node.Conditions.Count == 0)
            {
                return $"{path}: an '{node.Op}' group with no conditions. An empty AND group is vacuously "
                    + "true, so the rule would fire for every subject rather than none.";
            }

            for (var index = 0; index < node.Conditions.Count; index++)
            {
                var childProblem = FindStructuralProblem(node.Conditions[index], $"{path}.conditions[{index}]");

                if (childProblem is not null)
                    return childProblem;
            }

            return null;
        }

        if (!isLeaf)
            return $"{path}: this node has neither 'op' nor 'field', so it can never match.";

        if (string.IsNullOrWhiteSpace(node.Operator))
            return $"{path}: field '{node.Field}' has no 'operator', so it can never match.";

        if (!SupportedOperators.Contains(node.Operator))
        {
            return $"{path}: '{node.Operator}' is not a supported operator, so it can never match. Operator "
                + "names are case-sensitive. Supported: "
                + $"{string.Join(", ", SupportedOperators.Order(StringComparer.Ordinal))}.";
        }

        if (node.Value is null)
            return $"{path}: '{node.Field} {node.Operator}' has no 'value', so it can never match.";

        if (node.Operator == "In" && node.Value.Value.ValueKind != JsonValueKind.Array)
            return $"{path}: the 'In' operator needs an array 'value', so it can never match.";

        if (node.Operator == "Contains" && node.Value.Value.ValueKind != JsonValueKind.String)
            return $"{path}: the 'Contains' operator needs a string 'value', so it can never match.";

        return null;
    }

    private static bool EvaluateNode(ConditionNode node, IReadOnlyDictionary<string, object?> context)
    {
        if (!string.IsNullOrWhiteSpace(node.Op))
        {
            var children = node.Conditions ?? [];

            return string.Equals(node.Op, "OR", StringComparison.OrdinalIgnoreCase)
                ? children.Any(child => EvaluateNode(child, context))
                : children.All(child => EvaluateNode(child, context)); // default AND; an empty group is vacuously true
        }

        if (string.IsNullOrWhiteSpace(node.Field) || string.IsNullOrWhiteSpace(node.Operator))
            return false;

        context.TryGetValue(node.Field, out var actual);

        return EvaluateLeaf(actual, node.Operator, node.Value);
    }

    private static bool EvaluateLeaf(object? actual, string @operator, JsonElement? value)
    {
        switch (@operator)
        {
            case "Equals":
                return value is { } equalsValue && ValuesEqual(actual, equalsValue);

            case "NotEquals":
                return !(value is { } notEqualsValue && ValuesEqual(actual, notEqualsValue));

            case "Contains":
            {
                if (value is not { ValueKind: JsonValueKind.String } containsValue || actual is null)
                    return false;

                return actual.ToString()!.Contains(containsValue.GetString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);
            }

            case "In":
            {
                if (value is not { ValueKind: JsonValueKind.Array } arrayValue)
                    return false;

                return arrayValue.EnumerateArray().Any(item => ValuesEqual(actual, item));
            }

            case "GreaterThan" or "GreaterThanOrEqual" or "LessThan" or "LessThanOrEqual":
            {
                if (!TryToDecimal(actual, out var actualDecimal) || value is null || !TryJsonToDecimal(value.Value, out var valueDecimal))
                    return false;

                return @operator switch
                {
                    "GreaterThan" => actualDecimal > valueDecimal,
                    "GreaterThanOrEqual" => actualDecimal >= valueDecimal,
                    "LessThan" => actualDecimal < valueDecimal,
                    "LessThanOrEqual" => actualDecimal <= valueDecimal,
                    _ => false
                };
            }

            default:
                return false;
        }
    }

    private static bool ValuesEqual(object? actual, JsonElement value)
    {
        if (actual is null)
            return value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined;

        if (value.ValueKind is JsonValueKind.Number && TryToDecimal(actual, out var actualDecimal) && TryJsonToDecimal(value, out var valueDecimal))
            return actualDecimal == valueDecimal;

        if (value.ValueKind is JsonValueKind.True or JsonValueKind.False && actual is bool actualBool)
            return actualBool == value.GetBoolean();

        if (value.ValueKind is JsonValueKind.String)
            return string.Equals(actual.ToString(), value.GetString(), StringComparison.OrdinalIgnoreCase);

        return false;
    }

    private static bool TryToDecimal(object? actual, out decimal result)
    {
        switch (actual)
        {
            case decimal d:
                result = d;
                return true;
            case int or long or short or byte:
                result = Convert.ToDecimal(actual);
                return true;
            case double or float:
                result = Convert.ToDecimal(actual);
                return true;
            case string s when decimal.TryParse(s, out var parsed):
                result = parsed;
                return true;
            default:
                result = 0;
                return false;
        }
    }

    private static bool TryJsonToDecimal(JsonElement value, out decimal result)
    {
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out result))
            return true;

        if (value.ValueKind == JsonValueKind.String && decimal.TryParse(value.GetString(), out result))
            return true;

        result = 0;
        return false;
    }

    private sealed class ConditionNode
    {
        public string? Op { get; set; }

        public List<ConditionNode>? Conditions { get; set; }

        public string? Field { get; set; }

        public string? Operator { get; set; }

        [JsonConverter(typeof(JsonElementNullableConverter))]
        public JsonElement? Value { get; set; }
    }

    /// <summary>Deserializing a JSON property declared as <c>JsonElement?</c> needs a converter --
    /// <see cref="JsonElement"/> is a struct and System.Text.Json has no built-in support for the
    /// nullable wrapper over it.</summary>
    private sealed class JsonElementNullableConverter : JsonConverter<JsonElement?>
    {
        public override JsonElement? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            JsonDocument.ParseValue(ref reader).RootElement.Clone();

        public override void Write(Utf8JsonWriter writer, JsonElement? value, JsonSerializerOptions options)
        {
            if (value is { } element)
                element.WriteTo(writer);
            else
                writer.WriteNullValue();
        }
    }
}
