using System.Text.Json;
using System.Text.Json.Serialization;
using GreenLand.Domain.Entities.Workflow;

namespace GreenLand.Application.Features.Workflow.Engine;

/// <summary>
/// Deserializes a definition version's StepsJson into a <see cref="WorkflowGraph"/>. Parsing is
/// strict about shape (unknown step types and malformed JSON are errors) but leaves semantic rules
/// (reachability, references, resolver completeness) to <see cref="WorkflowGraphValidator"/>.
/// </summary>
public static class WorkflowGraphParser
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    public static bool TryParse(string stepsJson, out WorkflowGraph? graph, out List<string> errors)
    {
        graph = null;
        errors = [];

        StepsDocument? document;
        try
        {
            document = JsonSerializer.Deserialize<StepsDocument>(stepsJson, SerializerOptions);
        }
        catch (JsonException exception)
        {
            errors.Add($"Steps JSON is malformed: {exception.Message}");
            return false;
        }

        if (document is null)
        {
            errors.Add("Steps JSON is empty.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(document.Start))
            errors.Add("A 'start' step key is required.");

        if (document.Steps is null || document.Steps.Count == 0)
        {
            errors.Add("At least one step is required.");
            return false;
        }

        var steps = new Dictionary<string, WorkflowGraphStep>(StringComparer.Ordinal);

        foreach (var step in document.Steps)
        {
            if (string.IsNullOrWhiteSpace(step.Key))
            {
                errors.Add("Every step requires a non-empty 'key'.");
                continue;
            }

            var key = step.Key.Trim();

            if (steps.ContainsKey(key))
            {
                errors.Add($"Step key '{key}' is defined more than once.");
                continue;
            }

            if (!Enum.TryParse<WorkflowStepType>(step.Type, ignoreCase: false, out var type))
            {
                errors.Add($"Step '{key}' has unknown type '{step.Type}'.");
                continue;
            }

            var priority = WorkflowTaskPriority.Normal;
            if (step.Priority is not null && !Enum.TryParse(step.Priority, ignoreCase: false, out priority))
            {
                errors.Add($"Step '{key}' has unknown priority '{step.Priority}'.");
                continue;
            }

            var policy = WorkflowApprovalPolicy.Any;
            if (step.Policy is not null && !Enum.TryParse(step.Policy, ignoreCase: false, out policy))
            {
                errors.Add($"Step '{key}' has unknown approval policy '{step.Policy}'.");
                continue;
            }

            steps[key] = new WorkflowGraphStep(
                key,
                type,
                Trimmed(step.Name),
                Trimmed(step.Next),
                MapAssignee(step.Assignee),
                Trimmed(step.TaskTitle),
                priority,
                policy,
                step.QuorumCount,
                step.DisallowSelfApproval ?? false,
                step.SlaHours,
                step.ReminderAtPercent,
                MapAssignee(step.EscalateTo),
                step.DelayMinutes,
                Trimmed(step.OnReject),
                step.Condition is null ? null : new WorkflowConditionSpec(
                    step.Condition.Left?.Trim() ?? string.Empty,
                    step.Condition.Op?.Trim() ?? string.Empty,
                    step.Condition.Right?.Trim() ?? string.Empty),
                Trimmed(step.WhenTrue),
                Trimmed(step.WhenFalse),
                MapAssignee(step.Recipient),
                Trimmed(step.NotificationTitle),
                Trimmed(step.NotificationBody),
                Trimmed(step.TemplateCode)?.ToUpperInvariant(),
                Trimmed(step.Outcome));
        }

        if (errors.Count > 0)
            return false;

        graph = new WorkflowGraph(document.Start!.Trim(), steps);
        return true;
    }

    private static WorkflowAssigneeSpec? MapAssignee(AssigneeDocument? assignee) =>
        assignee is null
            ? null
            : new WorkflowAssigneeSpec(
                assignee.Resolver?.Trim() ?? string.Empty, assignee.UserId,
                Trimmed(assignee.RoleName), Trimmed(assignee.ContextKey));

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed record StepsDocument(
        string? Start,
        List<StepDocument>? Steps);

    private sealed record StepDocument(
        string? Key,
        string? Type,
        string? Name,
        string? Next,
        AssigneeDocument? Assignee,
        string? TaskTitle,
        string? Priority,
        string? Policy,
        int? QuorumCount,
        bool? DisallowSelfApproval,
        [property: JsonPropertyName("slaHours")] int? SlaHours,
        int? ReminderAtPercent,
        AssigneeDocument? EscalateTo,
        int? DelayMinutes,
        string? OnReject,
        ConditionDocument? Condition,
        string? WhenTrue,
        string? WhenFalse,
        AssigneeDocument? Recipient,
        string? NotificationTitle,
        string? NotificationBody,
        string? TemplateCode,
        string? Outcome);

    private sealed record AssigneeDocument(string? Resolver, Guid? UserId, string? RoleName, string? ContextKey);

    private sealed record ConditionDocument(string? Left, string? Op, string? Right);
}
