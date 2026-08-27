using GreenLand.Domain.Entities.Workflow;

namespace GreenLand.Application.Features.Workflow.Engine;

/// <summary>
/// Parsed, in-memory form of a definition version's StepsJson. The graph is orchestration
/// configuration only — conditions read whitelisted context keys, never module data (spec §14).
/// </summary>
public sealed record WorkflowGraph(
    string Start,
    IReadOnlyDictionary<string, WorkflowGraphStep> Steps);

public sealed record WorkflowGraphStep(
    string Key,
    WorkflowStepType Type,
    string? Name,
    string? Next,
    WorkflowAssigneeSpec? Assignee,
    string? TaskTitle,
    WorkflowTaskPriority Priority,
    int? SlaHours,
    string? OnReject,
    WorkflowConditionSpec? Condition,
    string? WhenTrue,
    string? WhenFalse,
    WorkflowAssigneeSpec? Recipient,
    string? NotificationTitle,
    string? NotificationBody,
    string? Outcome);

/// <summary>Approver/recipient resolution rule (spec §17). Resolvers: SpecificUser, Role, Initiator.</summary>
public sealed record WorkflowAssigneeSpec(string Resolver, Guid? UserId, string? RoleName);

/// <summary>Deterministic routing rule over context keys (spec §14). Ops: Eq, Ne, Gt, Ge, Lt, Le.</summary>
public sealed record WorkflowConditionSpec(string Left, string Op, string Right);

public static class WorkflowResolverTypes
{
    public const string SpecificUser = "SpecificUser";
    public const string Role = "Role";
    public const string Initiator = "Initiator";

    public static readonly IReadOnlyList<string> All = [SpecificUser, Role, Initiator];
}

public static class WorkflowConditionOps
{
    public static readonly IReadOnlyList<string> All = ["Eq", "Ne", "Gt", "Ge", "Lt", "Le"];
}

public static class WorkflowTerminalOutcomes
{
    public const string Completed = "Completed";
    public const string Rejected = "Rejected";
    public const string Cancelled = "Cancelled";

    public static readonly IReadOnlyList<string> All = [Completed, Rejected, Cancelled];
}
