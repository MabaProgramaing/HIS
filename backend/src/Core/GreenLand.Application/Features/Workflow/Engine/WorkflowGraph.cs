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
    WorkflowApprovalPolicy Policy,
    int? QuorumCount,
    bool DisallowSelfApproval,
    int? SlaHours,
    int? ReminderAtPercent,
    WorkflowAssigneeSpec? EscalateTo,
    int? DelayMinutes,
    string? OnReject,
    WorkflowConditionSpec? Condition,
    string? WhenTrue,
    string? WhenFalse,
    WorkflowAssigneeSpec? Recipient,
    string? NotificationTitle,
    string? NotificationBody,
    string? TemplateCode,
    string? Outcome);

/// <summary>
/// Approver/recipient resolution rule (spec §17). Resolvers: SpecificUser, Role, Initiator, and
/// ContextUser — a user id supplied by the source module in the start context under
/// <paramref name="ContextKey"/> (the spec's "Entity Owner" pattern), keeping the platform out of
/// module org tables.
/// </summary>
public sealed record WorkflowAssigneeSpec(string Resolver, Guid? UserId, string? RoleName, string? ContextKey);

/// <summary>Deterministic routing rule over context keys (spec §14). Ops: Eq, Ne, Gt, Ge, Lt, Le.</summary>
public sealed record WorkflowConditionSpec(string Left, string Op, string Right);

public static class WorkflowResolverTypes
{
    public const string SpecificUser = "SpecificUser";
    public const string Role = "Role";
    public const string Initiator = "Initiator";
    public const string ContextUser = "ContextUser";

    /// <summary>
    /// Resolves the requester's direct manager from HR organizational data: the context key
    /// (default "employeeId") names the source employee, whose CurrentManagerId leads to the
    /// manager's linked AppUser. Read-only org lookup, per spec §17 "Direct Manager".
    /// </summary>
    public const string DirectManager = "DirectManager";

    public static readonly IReadOnlyList<string> All = [SpecificUser, Role, Initiator, ContextUser, DirectManager];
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
