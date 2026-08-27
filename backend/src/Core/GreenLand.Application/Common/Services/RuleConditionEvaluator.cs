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
/// </summary>
public static class RuleConditionEvaluator
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNameCaseInsensitive = true };

    public static bool Evaluate(string? conditionJson, IReadOnlyDictionary<string, object?> context)
    {
        if (string.IsNullOrWhiteSpace(conditionJson))
            return false;

        ConditionNode? root;

        try
        {
            root = JsonSerializer.Deserialize<ConditionNode>(conditionJson, SerializerOptions);
        }
        catch (JsonException)
        {
            return false;
        }

        return root is not null && EvaluateNode(root, context);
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
