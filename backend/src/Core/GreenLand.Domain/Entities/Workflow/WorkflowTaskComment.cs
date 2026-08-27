using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Workflow;

/// <summary>
/// A timestamped collaboration comment on a task (spec §31). Append-only by convention: comments
/// are never edited or deleted — corrections append a new comment.
/// </summary>
public sealed class WorkflowTaskComment : AuditableEntity
{
    public Guid WorkflowTaskId { get; private set; }

    public Guid WorkflowInstanceId { get; private set; }

    public Guid AuthorId { get; private set; }

    public string Text { get; private set; } = null!;

    private WorkflowTaskComment()
    {
    }

    public static WorkflowTaskComment Create(
        Guid workflowTaskId,
        Guid workflowInstanceId,
        Guid authorId,
        string text)
    {
        if (workflowTaskId == Guid.Empty)
            throw new ArgumentException("Task id is required.", nameof(workflowTaskId));

        if (workflowInstanceId == Guid.Empty)
            throw new ArgumentException("Workflow instance id is required.", nameof(workflowInstanceId));

        if (authorId == Guid.Empty)
            throw new ArgumentException("Author is required.", nameof(authorId));

        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Comment text is required.", nameof(text));

        return new WorkflowTaskComment
        {
            WorkflowTaskId = workflowTaskId,
            WorkflowInstanceId = workflowInstanceId,
            AuthorId = authorId,
            Text = text.Trim(),
        };
    }
}
