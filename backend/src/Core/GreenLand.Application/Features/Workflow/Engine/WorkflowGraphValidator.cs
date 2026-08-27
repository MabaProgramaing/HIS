using GreenLand.Domain.Entities.Workflow;

namespace GreenLand.Application.Features.Workflow.Engine;

/// <summary>
/// Publish-time graph validation (SWF-VER-004): reference integrity, per-type completeness,
/// reachability of every node and of a terminal outcome, and no automatic cycles. Rejection paths
/// (onReject/return) are excluded from cycle detection because they are human-gated.
/// </summary>
public static class WorkflowGraphValidator
{
    public static List<string> Validate(WorkflowGraph graph)
    {
        var errors = new List<string>();

        if (!graph.Steps.ContainsKey(graph.Start))
            errors.Add($"Start step '{graph.Start}' does not exist.");

        foreach (var step in graph.Steps.Values)
        {
            ValidateReferences(graph, step, errors);
            ValidateByType(graph, step, errors);
        }

        if (errors.Count > 0)
            return errors;

        ValidateReachability(graph, errors);
        ValidateNoAutomaticCycles(graph, errors);

        return errors;
    }

    private static void ValidateReferences(WorkflowGraph graph, WorkflowGraphStep step, List<string> errors)
    {
        foreach (var (label, target) in new (string, string?)[]
                 {
                     ("next", step.Next),
                     ("onReject", step.OnReject),
                     ("whenTrue", step.WhenTrue),
                     ("whenFalse", step.WhenFalse),
                 })
        {
            if (target is not null && !graph.Steps.ContainsKey(target))
                errors.Add($"Step '{step.Key}': {label} references unknown step '{target}'.");
        }
    }

    private static void ValidateByType(WorkflowGraph graph, WorkflowGraphStep step, List<string> errors)
    {
        switch (step.Type)
        {
            case WorkflowStepType.Approval:
            case WorkflowStepType.HumanTask:
                if (step.Assignee is null)
                    errors.Add($"Step '{step.Key}': an assignee resolver is required.");
                else
                    ValidateAssignee(step.Key, "assignee", step.Assignee, errors);

                if (step.TaskTitle is null)
                    errors.Add($"Step '{step.Key}': a task title is required.");

                if (step.Next is null)
                    errors.Add($"Step '{step.Key}': 'next' is required.");

                if (step.SlaHours is < 1)
                    errors.Add($"Step '{step.Key}': slaHours must be positive.");

                if (step.ReminderAtPercent is < 1 or > 99)
                    errors.Add($"Step '{step.Key}': reminderAtPercent must be between 1 and 99.");

                if ((step.ReminderAtPercent is not null || step.EscalateTo is not null) && step.SlaHours is null)
                    errors.Add($"Step '{step.Key}': reminders and escalation require slaHours.");

                if (step.EscalateTo is not null)
                    ValidateAssignee(step.Key, "escalateTo", step.EscalateTo, errors);

                if (step.Type == WorkflowStepType.HumanTask && step.Policy != WorkflowApprovalPolicy.Any)
                    errors.Add($"Step '{step.Key}': approval policies apply only to Approval steps.");

                if (step.Policy == WorkflowApprovalPolicy.Quorum && step.QuorumCount is null or < 1)
                    errors.Add($"Step '{step.Key}': a Quorum policy requires a positive quorumCount.");

                if (step.Policy != WorkflowApprovalPolicy.Quorum && step.QuorumCount is not null)
                    errors.Add($"Step '{step.Key}': quorumCount is only valid with the Quorum policy.");
                break;

            case WorkflowStepType.Condition:
                if (step.Condition is null)
                    errors.Add($"Step '{step.Key}': a condition is required.");
                else
                {
                    if (string.IsNullOrWhiteSpace(step.Condition.Left))
                        errors.Add($"Step '{step.Key}': condition 'left' context key is required.");

                    if (!WorkflowConditionOps.All.Contains(step.Condition.Op))
                        errors.Add($"Step '{step.Key}': condition op '{step.Condition.Op}' is not supported.");
                }

                if (step.WhenTrue is null || step.WhenFalse is null)
                    errors.Add($"Step '{step.Key}': both 'whenTrue' and 'whenFalse' branches are required.");
                break;

            case WorkflowStepType.Notification:
                if (step.Recipient is null)
                    errors.Add($"Step '{step.Key}': a recipient resolver is required.");
                else
                    ValidateAssignee(step.Key, "recipient", step.Recipient, errors);

                if (step.TemplateCode is null && (step.NotificationTitle is null || step.NotificationBody is null))
                    errors.Add($"Step '{step.Key}': either a templateCode or notificationTitle + notificationBody is required.");

                if (step.TemplateCode is not null && (step.NotificationTitle is not null || step.NotificationBody is not null))
                    errors.Add($"Step '{step.Key}': templateCode and inline notification text are mutually exclusive.");

                if (step.Next is null)
                    errors.Add($"Step '{step.Key}': 'next' is required.");
                break;

            case WorkflowStepType.Terminal:
                if (step.Outcome is null || !WorkflowTerminalOutcomes.All.Contains(step.Outcome))
                    errors.Add($"Step '{step.Key}': terminal outcome must be one of {string.Join(", ", WorkflowTerminalOutcomes.All)}.");
                break;

            case WorkflowStepType.Timer:
                if (step.DelayMinutes is null or < 1)
                    errors.Add($"Step '{step.Key}': a Timer step requires a positive delayMinutes.");

                if (step.Next is null)
                    errors.Add($"Step '{step.Key}': 'next' is required.");
                break;

            default:
                errors.Add($"Step '{step.Key}': unsupported step type '{step.Type}'.");
                break;
        }
    }

    private static void ValidateAssignee(string stepKey, string role, WorkflowAssigneeSpec spec, List<string> errors)
    {
        if (!WorkflowResolverTypes.All.Contains(spec.Resolver))
        {
            errors.Add($"Step '{stepKey}': {role} resolver '{spec.Resolver}' is not supported.");
            return;
        }

        if (spec.Resolver == WorkflowResolverTypes.SpecificUser && (spec.UserId is null || spec.UserId == Guid.Empty))
            errors.Add($"Step '{stepKey}': {role} resolver SpecificUser requires a userId.");

        if (spec.Resolver == WorkflowResolverTypes.Role && string.IsNullOrWhiteSpace(spec.RoleName))
            errors.Add($"Step '{stepKey}': {role} resolver Role requires a roleName.");

        if (spec.Resolver == WorkflowResolverTypes.ContextUser && string.IsNullOrWhiteSpace(spec.ContextKey))
            errors.Add($"Step '{stepKey}': {role} resolver ContextUser requires a contextKey.");
    }

    private static void ValidateReachability(WorkflowGraph graph, List<string> errors)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>();
        queue.Enqueue(graph.Start);
        var terminalReachable = false;

        while (queue.Count > 0)
        {
            var key = queue.Dequeue();
            if (!visited.Add(key))
                continue;

            var step = graph.Steps[key];
            if (step.Type == WorkflowStepType.Terminal)
                terminalReachable = true;

            foreach (var target in new[] { step.Next, step.OnReject, step.WhenTrue, step.WhenFalse })
            {
                if (target is not null)
                    queue.Enqueue(target);
            }
        }

        if (!terminalReachable)
            errors.Add("No terminal step is reachable from the start step.");

        foreach (var key in graph.Steps.Keys.Where(k => !visited.Contains(k)))
            errors.Add($"Step '{key}' is unreachable from the start step.");

        // Every non-terminal reachable path must be able to end: approval steps without an
        // explicit onReject fall back to terminal rejection, so only 'next' chains matter and
        // they are covered by the terminal-reachability check above.
    }

    private static void ValidateNoAutomaticCycles(WorkflowGraph graph, List<string> errors)
    {
        var state = new Dictionary<string, int>(StringComparer.Ordinal);

        bool Visit(string key)
        {
            if (state.TryGetValue(key, out var s))
                return s == 1;

            state[key] = 1;
            var step = graph.Steps[key];

            foreach (var target in new[] { step.Next, step.WhenTrue, step.WhenFalse })
            {
                if (target is not null && Visit(target))
                    return true;
            }

            state[key] = 2;
            return false;
        }

        if (Visit(graph.Start))
            errors.Add("The step graph contains a cycle through automatic transitions (next/whenTrue/whenFalse).");
    }
}
