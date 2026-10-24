using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Workflow;

public enum QueueTaskStatus
{
    /// <summary>Waiting in its queue; anyone working the queue can take it.</summary>
    Open = 1,

    /// <summary>Someone took it (or was given it) and is on it.</summary>
    Claimed = 2,

    Completed = 3,

    Cancelled = 4,
}

/// <summary>
/// A unit of operational work on the shared task platform that is not an approval step: it sits in a
/// <b>queue</b> (a ward, a bench, a desk -- whatever the owning module names in <see cref="QueueKey"/>), may be
/// taken by one person, is due at a time, can repeat, and escalates when it runs late.
///
/// <para>
/// <see cref="WorkflowTask"/> is the approval engine's work item: one assignee, bound to a workflow instance
/// and step. Routine clinical work (turn a patient every two hours, check a drip) has no instance and is
/// owned by a team rather than one person, so it lives here instead -- the same platform, not a module's
/// private engine (EMR spec §62). The owning module decides what the work is and who escalations go to
/// (through its escalation policy); this type only knows the lifecycle.
/// </para>
/// </summary>
public sealed class QueueTask : AuditableEntity
{
    public const int MaxTitleLength = 200;
    public const int MaxTextLength = 1000;
    public const int MaxKeyLength = 120;

    /// <summary>The module that owns the work, e.g. "emr".</summary>
    public string SourceModule { get; private set; } = null!;

    /// <summary>What the work is about, e.g. "Patient".</summary>
    public string SourceEntityType { get; private set; } = null!;

    public string SourceEntityId { get; private set; } = null!;

    /// <summary>The queue the work sits in, named by the module (e.g. "emr:ward:{id}").</summary>
    public string QueueKey { get; private set; } = null!;

    /// <summary>The module's coded type of work (a catalog item it owns); <see cref="Title"/> keeps the text.</summary>
    public Guid? TaskTypeItemId { get; private set; }

    public string Title { get; private set; } = null!;

    public string? Instructions { get; private set; }

    public WorkflowTaskPriority Priority { get; private set; }

    public DateTimeOffset DueAt { get; private set; }

    /// <summary>How long past due before the second escalation level.</summary>
    public int GraceMinutes { get; private set; }

    public Guid? AssigneeId { get; private set; }

    public QueueTaskStatus Status { get; private set; }

    public DateTimeOffset? ClaimedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public Guid? CompletedBy { get; private set; }

    public string? CompletionNote { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public Guid? CancelledBy { get; private set; }

    public Guid? CancellationReasonItemId { get; private set; }

    public string? CancellationReason { get; private set; }

    /// <summary>Repeats every this many minutes after its due time, until <see cref="RepeatUntil"/>; null for a one-off.</summary>
    public int? RepeatEveryMinutes { get; private set; }

    public DateTimeOffset? RepeatUntil { get; private set; }

    /// <summary>The first task of a repeating series (its own id for a one-off or the first occurrence).</summary>
    public Guid SeriesId { get; private set; }

    /// <summary>0 = on time, 1 = overdue (first level told), 2 = escalated (second level told).</summary>
    public int EscalationLevel { get; private set; }

    public DateTimeOffset? OverdueNotifiedAt { get; private set; }

    public DateTimeOffset? EscalatedAt { get; private set; }

    public string? DeepLink { get; private set; }

    private QueueTask()
    {
    }

    public static QueueTask Create(
        string sourceModule,
        string sourceEntityType,
        string sourceEntityId,
        string queueKey,
        string title,
        DateTimeOffset dueAt,
        int graceMinutes,
        WorkflowTaskPriority priority = WorkflowTaskPriority.Normal,
        Guid? taskTypeItemId = null,
        string? instructions = null,
        Guid? assigneeId = null,
        int? repeatEveryMinutes = null,
        DateTimeOffset? repeatUntil = null,
        string? deepLink = null)
    {
        if (graceMinutes < 0)
            throw new ArgumentOutOfRangeException(nameof(graceMinutes), "The grace period cannot be negative.");

        if (repeatEveryMinutes is <= 0)
            throw new ArgumentOutOfRangeException(nameof(repeatEveryMinutes), "A repeat interval must be positive.");

        if (repeatEveryMinutes is null && repeatUntil is not null)
            throw new ArgumentException("An end of repetition needs a repeat interval.", nameof(repeatUntil));

        if (repeatUntil is { } until && until < dueAt)
            throw new ArgumentException("The repetition cannot end before the first occurrence.", nameof(repeatUntil));

        if (assigneeId == Guid.Empty)
            throw new ArgumentException("An assignee, when given, cannot be empty.", nameof(assigneeId));

        var task = new QueueTask
        {
            SourceModule = Key(sourceModule, nameof(sourceModule)),
            SourceEntityType = Key(sourceEntityType, nameof(sourceEntityType)),
            SourceEntityId = Key(sourceEntityId, nameof(sourceEntityId)),
            QueueKey = Key(queueKey, nameof(queueKey)),
            TaskTypeItemId = taskTypeItemId,
            Title = Text(title, MaxTitleLength, nameof(title))!,
            Instructions = OptionalText(instructions),
            Priority = priority,
            DueAt = dueAt,
            GraceMinutes = graceMinutes,
            AssigneeId = assigneeId,
            Status = assigneeId is null ? QueueTaskStatus.Open : QueueTaskStatus.Claimed,
            RepeatEveryMinutes = repeatEveryMinutes,
            RepeatUntil = repeatUntil,
            DeepLink = string.IsNullOrWhiteSpace(deepLink) ? null : deepLink.Trim(),
        };

        task.SeriesId = task.Id;
        return task;
    }

    public bool IsOpen => Status is QueueTaskStatus.Open or QueueTaskStatus.Claimed;

    public bool IsOverdue(DateTimeOffset now) => IsOpen && DueAt <= now;

    /// <summary>The person takes it themselves.</summary>
    public void Claim(Guid userId, DateTimeOffset at) => Assign(userId, at);

    /// <summary>Given to a named person (by themselves or a supervisor).</summary>
    public void Assign(Guid userId, DateTimeOffset at)
    {
        EnsureOpen();

        if (userId == Guid.Empty)
            throw new ArgumentException("A person is required.", nameof(userId));

        AssigneeId = userId;
        Status = QueueTaskStatus.Claimed;
        ClaimedAt = at;
    }

    /// <summary>Back to the queue for anyone to take.</summary>
    public void Release()
    {
        EnsureOpen();
        AssigneeId = null;
        Status = QueueTaskStatus.Open;
        ClaimedAt = null;
    }

    /// <summary>The queue changed (e.g. the patient moved to another ward); open work follows.</summary>
    public void MoveToQueue(string queueKey)
    {
        EnsureOpen();
        QueueKey = Key(queueKey, nameof(queueKey));
    }

    /// <summary>Done. For a repeating task, returns the next occurrence (to be added by the caller), or null.</summary>
    public QueueTask? Complete(Guid userId, DateTimeOffset at, string? note)
    {
        EnsureOpen();

        if (userId == Guid.Empty)
            throw new ArgumentException("A person is required.", nameof(userId));

        Status = QueueTaskStatus.Completed;
        CompletedAt = at;
        CompletedBy = userId;
        CompletionNote = OptionalText(note);
        AssigneeId ??= userId;

        return NextOccurrence();
    }

    /// <summary>
    /// Not done, with a coded reason. Cancelling one occurrence of a repeating task leaves the series going
    /// (the next occurrence is returned); cancelling the series stops it.
    /// </summary>
    public QueueTask? Cancel(Guid userId, DateTimeOffset at, Guid? reasonItemId, string reason, bool wholeSeries)
    {
        EnsureOpen();

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required.", nameof(reason));

        Status = QueueTaskStatus.Cancelled;
        CancelledAt = at;
        CancelledBy = userId == Guid.Empty ? null : userId;
        CancellationReasonItemId = reasonItemId;
        CancellationReason = Text(reason, MaxTextLength, nameof(reason));

        return wholeSeries ? null : NextOccurrence();
    }

    /// <summary>First escalation level: the task is past due and its first-level recipients were told.</summary>
    public void MarkOverdueNotified(DateTimeOffset at)
    {
        if (!IsOpen || EscalationLevel >= 1)
            return;

        EscalationLevel = 1;
        OverdueNotifiedAt = at;
    }

    /// <summary>Second level: still open after the grace period; the supervisors were told.</summary>
    public void MarkEscalated(DateTimeOffset at)
    {
        if (!IsOpen || EscalationLevel >= 2)
            return;

        OverdueNotifiedAt ??= at;
        EscalationLevel = 2;
        EscalatedAt = at;
    }

    /// <summary>The escalation level the task should be at, at <paramref name="now"/>.</summary>
    public int DueEscalationLevel(DateTimeOffset now) =>
        !IsOpen || DueAt > now ? 0
        : DueAt.AddMinutes(GraceMinutes) <= now ? 2
        : 1;

    private QueueTask? NextOccurrence()
    {
        if (RepeatEveryMinutes is not { } every)
            return null;

        var next = DueAt.AddMinutes(every);

        if (RepeatUntil is { } until && next > until)
            return null;

        var occurrence = new QueueTask
        {
            SourceModule = SourceModule,
            SourceEntityType = SourceEntityType,
            SourceEntityId = SourceEntityId,
            QueueKey = QueueKey,
            TaskTypeItemId = TaskTypeItemId,
            Title = Title,
            Instructions = Instructions,
            Priority = Priority,
            DueAt = next,
            GraceMinutes = GraceMinutes,
            Status = QueueTaskStatus.Open,
            RepeatEveryMinutes = RepeatEveryMinutes,
            RepeatUntil = RepeatUntil,
            SeriesId = SeriesId,
            DeepLink = DeepLink,
        };

        return occurrence;
    }

    private void EnsureOpen()
    {
        if (!IsOpen)
            throw new InvalidOperationException($"This task is already {Status.ToString().ToLowerInvariant()}.");
    }

    private static string Key(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("A value is required.", name);

        var trimmed = value.Trim();
        return trimmed.Length <= MaxKeyLength ? trimmed : throw new ArgumentException($"At most {MaxKeyLength} characters.", name);
    }

    private static string? Text(string? value, int max, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("A value is required.", name);

        var trimmed = value.Trim();
        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }

    private static string? OptionalText(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim() is var t && t.Length > MaxTextLength ? t[..MaxTextLength] : value.Trim();
}
