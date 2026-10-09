using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Notifications;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.QueueTasks;

/// <summary>Who to tell about a late queue task, and what to say.</summary>
public sealed record QueueTaskEscalationMessage(
    IReadOnlyList<Guid> RecipientIds, string Title, string Body, NotificationKeys? Keys = null, string? DeepLink = null);

/// <summary>
/// A module's say in escalating its own queue tasks: the platform decides <em>when</em> (past due → level 1,
/// past due plus the task's grace → level 2); the owning module decides <em>who</em> -- a ward's nurse and
/// charge nurse, a lab bench's lead -- because only it knows its queues.
/// </summary>
public interface IQueueTaskEscalationPolicy
{
    /// <summary>The <see cref="QueueTask.SourceModule"/> this policy answers for.</summary>
    string SourceModule { get; }

    /// <summary>The message for <paramref name="level"/> (1 or 2), or null to tell nobody.</summary>
    Task<QueueTaskEscalationMessage?> ResolveAsync(QueueTask task, int level, CancellationToken cancellationToken);
}

/// <summary>
/// Moves every late open queue task to the escalation level its due time and grace call for, telling the
/// recipients the owning module names. Runs every minute; idempotent, since a task only ever moves up.
/// A task found already past its grace (the sweep was down) goes straight to level 2.
/// </summary>
public sealed record EscalateOverdueQueueTasksCommand : ICommand<Result<int>>, ISystemDispatchedRequest;

public sealed class EscalateOverdueQueueTasksCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider clock, IEnumerable<IQueueTaskEscalationPolicy> policies)
    : IRequestHandler<EscalateOverdueQueueTasksCommand, Result<int>>
{
    public async Task<Result<int>> Handle(EscalateOverdueQueueTasksCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var byModule = policies.ToDictionary(p => p.SourceModule, StringComparer.OrdinalIgnoreCase);

        // Filtered by time in memory: the open, not-yet-fully-escalated set is small, and this keeps the
        // query portable to the SQLite test provider.
        var candidates = await dbContext.QueueTasks
            .Where(t => (t.Status == QueueTaskStatus.Open || t.Status == QueueTaskStatus.Claimed) && t.EscalationLevel < 2)
            .ToListAsync(cancellationToken);

        var moved = 0;

        foreach (var task in candidates)
        {
            var level = task.DueEscalationLevel(now);

            if (level <= task.EscalationLevel)
                continue;

            if (byModule.TryGetValue(task.SourceModule, out var policy)
                && await policy.ResolveAsync(task, level, cancellationToken) is { } message)
            {
                var category = level == 2 ? WorkflowNotificationCategories.Escalation : WorkflowNotificationCategories.SlaReminder;
                var recipients = await NotificationPreferencePolicy.FilterRecipientsAsync(
                    dbContext, message.RecipientIds.Distinct().ToList(), category, cancellationToken);

                foreach (var recipientId in recipients)
                {
                    var notification = WorkflowNotification.Create(recipientId, message.Title, message.Body, category, deepLink: message.DeepLink);
                    notification.Localize(message.Keys);
                    dbContext.WorkflowNotifications.Add(notification);
                }
            }

            if (level == 2)
                task.MarkEscalated(now);
            else
                task.MarkOverdueNotified(now);

            unitOfWork.Repository<QueueTask>().Update(task);
            moved++;
        }

        if (moved > 0)
            await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(moved);
    }
}
