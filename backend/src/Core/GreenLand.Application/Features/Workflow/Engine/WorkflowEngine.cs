using System.Text.Json;
using System.Text.RegularExpressions;
using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Engine;

/// <summary>
/// Advances one workflow instance through its pinned step graph. Automatic steps (Condition,
/// Notification, Terminal) run synchronously inside the calling command's transaction; waiting
/// steps (Approval, HumanTask) create tasks and stop. Every transition is appended to the
/// workflow audit trail (spec §51). The engine never touches module business data (SWF-GOV-003).
/// </summary>
public sealed class WorkflowEngine(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
{
    // Bounds a single synchronous advance so a mis-published graph cannot spin (validator also
    // rejects automatic cycles; this is defense in depth).
    private const int MaxAutomaticSteps = 100;

    private readonly WorkflowNotifier notifier = new(dbContext);

    public async Task<Result> RunAsync(
        WorkflowInstance instance,
        WorkflowGraph graph,
        string stepKey,
        CancellationToken cancellationToken)
    {
        var currentKey = stepKey;

        for (var iteration = 0; iteration < MaxAutomaticSteps; iteration++)
        {
            if (!graph.Steps.TryGetValue(currentKey, out var step))
                return FailInstance(instance, $"Step '{currentKey}' does not exist in the published graph.");

            instance.MoveToStep(currentKey);
            var stepInstance = WorkflowStepInstance.Create(instance.Id, currentKey, step.Type, dateTimeProvider.UtcNow);
            dbContext.PlatformWorkflowStepInstances.Add(stepInstance);
            Audit(instance, WorkflowAuditEventTypes.StepActivated, stepKey: currentKey, details: $"type={step.Type}");

            switch (step.Type)
            {
                case WorkflowStepType.Terminal:
                {
                    stepInstance.Complete(dateTimeProvider.UtcNow);
                    var terminalResult = CompleteTerminal(instance, step);
                    if (terminalResult.IsFailure)
                        return terminalResult;

                    await NotifyInitiatorAsync(instance, step.Outcome!.ToLowerInvariant(), cancellationToken);
                    return Result.Success();
                }

                case WorkflowStepType.Condition:
                {
                    var evaluation = EvaluateCondition(instance, step);
                    if (evaluation.IsFailure)
                    {
                        stepInstance.Fail(dateTimeProvider.UtcNow, evaluation.FirstError.Message);
                        return FailInstance(instance, evaluation.FirstError.Message);
                    }

                    var branch = evaluation.Value ? step.WhenTrue! : step.WhenFalse!;
                    stepInstance.Complete(dateTimeProvider.UtcNow, $"result={evaluation.Value}; branch={branch}");
                    Audit(instance, WorkflowAuditEventTypes.StepCompleted, stepKey: currentKey,
                        details: $"condition {step.Condition!.Left} {step.Condition.Op} {step.Condition.Right} => {evaluation.Value}");
                    currentKey = branch;
                    continue;
                }

                case WorkflowStepType.Notification:
                {
                    var result = await CreateStepNotificationsAsync(instance, step, cancellationToken);
                    if (result.IsFailure)
                    {
                        stepInstance.Fail(dateTimeProvider.UtcNow, result.FirstError.Message);
                        return FailInstance(instance, result.FirstError.Message);
                    }

                    stepInstance.Complete(dateTimeProvider.UtcNow);
                    currentKey = step.Next!;
                    continue;
                }

                case WorkflowStepType.Approval:
                case WorkflowStepType.HumanTask:
                {
                    var result = await CreateTasksAsync(instance, step, stepInstance, cancellationToken);
                    if (result.IsFailure)
                    {
                        stepInstance.Fail(dateTimeProvider.UtcNow, result.FirstError.Message);
                        return FailInstance(instance, result.FirstError.Message);
                    }

                    instance.MarkWaiting();
                    return Result.Success();
                }

                case WorkflowStepType.Timer:
                {
                    dbContext.WorkflowTimers.Add(WorkflowTimer.Create(
                        instance.Id, WorkflowTimerType.StepDelay,
                        dateTimeProvider.UtcNow.AddMinutes(step.DelayMinutes!.Value),
                        stepInstanceId: stepInstance.Id));
                    Audit(instance, WorkflowAuditEventTypes.TimerScheduled, stepKey: step.Key,
                        details: $"delayMinutes={step.DelayMinutes}");
                    instance.MarkWaiting();
                    return Result.Success();
                }

                default:
                    stepInstance.Fail(dateTimeProvider.UtcNow, $"Unsupported step type '{step.Type}'.");
                    return FailInstance(instance, $"Unsupported step type '{step.Type}'.");
            }
        }

        return FailInstance(instance, "The workflow exceeded the maximum number of automatic steps.");
    }

    /// <summary>
    /// Records one actor's decision on an approval/human task, closes sibling tasks (ANY policy),
    /// completes the step and advances the instance. The caller has already verified the task is
    /// actionable and assigned to the actor; duplicate submissions are blocked structurally by the
    /// task status guard plus the unique decision-per-task index (AC-09).
    /// </summary>
    public async Task<Result> ApplyDecisionAsync(
        WorkflowInstance instance,
        WorkflowGraph graph,
        WorkflowTask task,
        WorkflowDecision? decision,
        Guid actorId,
        string? comment,
        CancellationToken cancellationToken)
    {
        if (!graph.Steps.TryGetValue(task.StepKey, out var step))
            return FailInstance(instance, $"Step '{task.StepKey}' does not exist in the published graph.");

        // Defense in depth for SoD (SWF-SOD-001): assignment-time exclusion prevents this normally,
        // but a reassignment could reintroduce the requester.
        if (step.DisallowSelfApproval && actorId == instance.InitiatorId)
            return Result.Failure(Error.Forbidden(
                "Workflow.SodViolation", "The requester may not approve their own request."));

        var now = dateTimeProvider.UtcNow;
        task.Complete(actorId, decision, comment, now);

        if (task.TaskType == WorkflowTaskType.Approval)
        {
            dbContext.WorkflowApprovalDecisions.Add(WorkflowApprovalDecision.Create(
                task.Id, instance.Id, task.StepKey, actorId, task.OnBehalfOfId ?? actorId,
                decision!.Value, comment, now));
        }

        Audit(instance, WorkflowAuditEventTypes.DecisionRecorded, stepKey: task.StepKey, taskId: task.Id,
            actorId: actorId, details: decision is null ? "completed" : $"decision={decision}");

        var pendingTaskTimers = await dbContext.WorkflowTimers
            .Where(t => t.TaskId == task.Id
                        && (t.Status == WorkflowTimerStatus.Scheduled || t.Status == WorkflowTimerStatus.Dispatched))
            .ToListAsync(cancellationToken);
        foreach (var timer in pendingTaskTimers)
            timer.Cancel();

        // Aggregate the step outcome under the configured policy (spec §18). All sibling tasks are
        // loaded tracked inside the command's transaction, so two concurrent decisions serialize on
        // the instance/task RowVersion tokens rather than double-counting.
        var stepTasks = await dbContext.WorkflowTasks
            .Where(t => t.StepInstanceId == task.StepInstanceId)
            .ToListAsync(cancellationToken);

        WorkflowDecision? stepOutcome;
        if (task.TaskType == WorkflowTaskType.HumanTask)
            stepOutcome = WorkflowDecision.Approved;
        else
            stepOutcome = step.Policy switch
            {
                WorkflowApprovalPolicy.All => decision == WorkflowDecision.Rejected
                    ? WorkflowDecision.Rejected
                    : stepTasks.All(t => t.Decision == WorkflowDecision.Approved)
                        ? WorkflowDecision.Approved
                        : null,
                WorkflowApprovalPolicy.Quorum => ComputeQuorumOutcome(stepTasks, step.QuorumCount!.Value),
                _ => decision,
            };

        if (stepOutcome is null)
            return Result.Success();

        foreach (var sibling in stepTasks.Where(t => t.Id != task.Id && t.IsActionable))
        {
            sibling.Cancel(now);
            Audit(instance, WorkflowAuditEventTypes.TaskCancelled, stepKey: task.StepKey, taskId: sibling.Id,
                details: "Sibling task closed after the step was decided.");
        }

        // Re-checked in memory: the task-level cancellation above may have already cancelled some
        // of these tracked rows, while the database still reports them as pending.
        var pendingStepTimers = await dbContext.WorkflowTimers
            .Where(t => t.StepInstanceId == task.StepInstanceId
                        && (t.Status == WorkflowTimerStatus.Scheduled || t.Status == WorkflowTimerStatus.Dispatched))
            .ToListAsync(cancellationToken);
        foreach (var timer in pendingStepTimers.Where(
                     t => t.Status is WorkflowTimerStatus.Scheduled or WorkflowTimerStatus.Dispatched))
            timer.Cancel();

        var stepInstance = await dbContext.PlatformWorkflowStepInstances
            .FirstAsync(s => s.Id == task.StepInstanceId, cancellationToken);
        stepInstance.Complete(now, $"outcome={stepOutcome}; policy={step.Policy}");
        Audit(instance, WorkflowAuditEventTypes.StepCompleted, stepKey: task.StepKey,
            details: $"outcome={stepOutcome}; policy={step.Policy}");

        if (stepOutcome == WorkflowDecision.Rejected)
        {
            if (step.OnReject is not null)
                return await RunAsync(instance, graph, step.OnReject, cancellationToken);

            instance.RejectTerminal(now, comment);
            Audit(instance, WorkflowAuditEventTypes.WorkflowRejected, stepKey: task.StepKey, actorId: actorId);
            await NotifyInitiatorAsync(instance, "rejected", cancellationToken);
            return Result.Success();
        }

        return await RunAsync(instance, graph, step.Next!, cancellationToken);
    }

    /// <summary>Approved once N approvals exist; Rejected as soon as quorum is arithmetically unreachable.</summary>
    private static WorkflowDecision? ComputeQuorumOutcome(List<WorkflowTask> stepTasks, int quorumCount)
    {
        var approvals = stepTasks.Count(t => t.Decision == WorkflowDecision.Approved);
        if (approvals >= quorumCount)
            return WorkflowDecision.Approved;

        var rejections = stepTasks.Count(t => t.Decision == WorkflowDecision.Rejected);
        return stepTasks.Count - rejections < quorumCount ? WorkflowDecision.Rejected : null;
    }

    private Result CompleteTerminal(WorkflowInstance instance, WorkflowGraphStep step)
    {
        var now = dateTimeProvider.UtcNow;

        switch (step.Outcome)
        {
            case WorkflowTerminalOutcomes.Completed:
                instance.Complete(now);
                Audit(instance, WorkflowAuditEventTypes.WorkflowCompleted, stepKey: step.Key);
                break;
            case WorkflowTerminalOutcomes.Rejected:
                instance.RejectTerminal(now, null);
                Audit(instance, WorkflowAuditEventTypes.WorkflowRejected, stepKey: step.Key);
                break;
            case WorkflowTerminalOutcomes.Cancelled:
                instance.Cancel(now, null);
                Audit(instance, WorkflowAuditEventTypes.WorkflowCancelled, stepKey: step.Key);
                break;
            default:
                return FailInstance(instance, $"Terminal step '{step.Key}' has unknown outcome '{step.Outcome}'.");
        }

        return Result.Success();
    }

    private async Task<Result> CreateTasksAsync(
        WorkflowInstance instance,
        WorkflowGraphStep step,
        WorkflowStepInstance stepInstance,
        CancellationToken cancellationToken)
    {
        var resolution = await ResolveUsersAsync(step.Assignee!, instance, cancellationToken);
        if (resolution.IsFailure)
            return Result.Failure(resolution.FirstError);

        var resolved = resolution.Value;
        if (step.DisallowSelfApproval && resolved.Remove(instance.InitiatorId) && resolved.Count == 0)
            return Result.Failure(Error.Conflict(
                "Workflow.SodNoEligibleApprover",
                $"Step '{step.Key}' resolved only the requester, who may not approve their own request."));

        if (step.Policy == WorkflowApprovalPolicy.Quorum && step.QuorumCount > resolved.Count)
            return Result.Failure(Error.Conflict(
                "Workflow.QuorumUnreachable",
                $"Step '{step.Key}' requires {step.QuorumCount} approvals but only {resolved.Count} eligible approvers resolved."));

        Audit(instance, WorkflowAuditEventTypes.ApproverResolved, stepKey: step.Key,
            details: $"resolver={step.Assignee!.Resolver}; policy={step.Policy}; resolved=[{string.Join(", ", resolved)}]");

        var context = ReadContext(instance);
        var title = RenderTemplate(step.TaskTitle!, context);
        var dueAt = step.SlaHours is { } slaHours ? dateTimeProvider.UtcNow.AddHours(slaHours) : (DateTimeOffset?)null;
        context.TryGetValue("deepLink", out var deepLink);
        var taskType = step.Type == WorkflowStepType.Approval ? WorkflowTaskType.Approval : WorkflowTaskType.HumanTask;

        var now = dateTimeProvider.UtcNow;

        // Window filter applied in memory: SQLite (used by the test fixture) cannot translate
        // DateTimeOffset comparisons. The delegator/revoked filters keep the query bounded.
        var candidateDelegations = await dbContext.PlatformWorkflowDelegations.AsNoTracking()
            .Where(d => !d.IsRevoked
                        && resolved.Contains(d.DelegatorId)
                        && (d.SourceModule == null || d.SourceModule == instance.SourceModule))
            .ToListAsync(cancellationToken);
        var activeDelegations = candidateDelegations.Where(d => d.IsActiveAt(now)).ToList();

        List<Guid>? escalationTargets = null;
        if (step.EscalateTo is not null)
        {
            var escalationResolution = await ResolveUsersAsync(step.EscalateTo, instance, cancellationToken);
            if (escalationResolution.IsFailure)
                return Result.Failure(escalationResolution.FirstError);
            escalationTargets = escalationResolution.Value;
        }

        foreach (var userId in resolved)
        {
            // Single-hop delegation at assignment time (SWF-DEL-005); a delegate who is the
            // requester on a SoD-guarded step keeps the work with the original principal.
            var assigneeId = userId;
            Guid? onBehalfOf = null;
            var delegation = activeDelegations.FirstOrDefault(d => d.DelegatorId == userId);
            if (delegation is not null
                && !(step.DisallowSelfApproval && delegation.DelegateId == instance.InitiatorId))
            {
                assigneeId = delegation.DelegateId;
                onBehalfOf = userId;
            }

            var task = WorkflowTask.Create(
                instance.Id, stepInstance.Id, step.Key, taskType, title,
                instance.SourceModule, instance.SourceEntityType, instance.SourceEntityId,
                assigneeId, step.Priority, dueAt, deepLink, onBehalfOf);
            dbContext.WorkflowTasks.Add(task);
            Audit(instance, WorkflowAuditEventTypes.TaskCreated, stepKey: step.Key, taskId: task.Id,
                details: $"assignee={assigneeId}; type={taskType}");

            if (onBehalfOf is not null)
                Audit(instance, WorkflowAuditEventTypes.DelegationApplied, stepKey: step.Key, taskId: task.Id,
                    details: $"delegator={onBehalfOf}; delegate={assigneeId}; delegationId={delegation!.Id}");

            await notifier.NotifyAsync(
                assigneeId,
                taskType == WorkflowTaskType.Approval ? "Approval required" : "New task assigned",
                title,
                WorkflowNotificationCategories.TaskAssigned,
                instance.Id,
                task.Id,
                deepLink,
                cancellationToken,
                // The body is the definition-authored task title, shown as written.
                new NotificationKeys(taskType == WorkflowTaskType.Approval ? "approvalRequired" : "newTaskAssigned"));

            if (step.SlaHours is { } sla && dueAt is { } due)
            {
                var reminderPercent = step.ReminderAtPercent ?? 50;
                dbContext.WorkflowTimers.Add(WorkflowTimer.Create(
                    instance.Id, WorkflowTimerType.SlaReminder,
                    now.AddHours(sla * reminderPercent / 100.0),
                    stepInstanceId: stepInstance.Id, taskId: task.Id));

                if (escalationTargets is not null)
                {
                    dbContext.WorkflowTimers.Add(WorkflowTimer.Create(
                        instance.Id, WorkflowTimerType.Escalation, due,
                        stepInstanceId: stepInstance.Id, taskId: task.Id,
                        payloadJson: JsonSerializer.Serialize(escalationTargets)));
                }
            }
        }

        return Result.Success();
    }

    /// <summary>
    /// Notifies a step's recipients, each in their own language (HIS-230, spec §35).
    ///
    /// <para>
    /// <b>What changed and why it had to.</b> HIS-207 made the renderer locale-aware and read the locale from
    /// the instance context — the only place it could, because the context is serialised at
    /// <c>StartWorkflowCommandHandler</c> long before recipients are resolved. So one body was rendered
    /// before this loop and every recipient got it. That met the letter of "locale-aware" and none of §35's
    /// intent: an Arabic-speaking approver received English whenever an English-speaking colleague happened
    /// to start the workflow.
    /// </para>
    ///
    /// <para>
    /// <b>Rendering moved inside the recipient set, but NOT once per person.</b> The locales across the
    /// recipients are resolved first and each distinct one is rendered once. A step notifying forty people
    /// costs the same template lookups as one notifying two, as long as they read the same languages — which
    /// is the number this change could quietly have ruined. With this product's two supported languages the
    /// worst case is two renders per step regardless of recipient count.
    /// </para>
    ///
    /// <para>
    /// <b>The fallback is unchanged and is the property that must not regress.</b> A recipient with no
    /// preference falls to the instance's locale exactly as before; a recipient whose language has no
    /// published template falls to <c>en</c> inside <see cref="RenderFromTemplateAsync"/>, which HIS-207
    /// wrote and this task did not touch. A step with no <c>TemplateCode</c> still renders its inline title
    /// and body once — there is nothing localised to choose between.
    /// </para>
    /// </summary>
    private async Task<Result> CreateStepNotificationsAsync(
        WorkflowInstance instance,
        WorkflowGraphStep step,
        CancellationToken cancellationToken)
    {
        var resolution = await ResolveUsersAsync(step.Recipient!, instance, cancellationToken);
        if (resolution.IsFailure)
            return Result.Failure(resolution.FirstError);

        var context = ReadContext(instance);

        if (step.TemplateCode is null)
        {
            // No template, nothing to localise: the inline strings are authored on the definition in one
            // language and substituting per recipient would render the same text N times.
            var title = RenderTemplate(step.NotificationTitle!, context);
            var body = RenderTemplate(step.NotificationBody!, context);

            foreach (var userId in resolution.Value)
            {
                await notifier.NotifyAsync(
                    userId, title, body, WorkflowNotificationCategories.WorkflowStep, instance.Id,
                    deepLink: WorkflowSourceLinks.For(instance), cancellationToken: cancellationToken);
            }

            Audit(instance, WorkflowAuditEventTypes.NotificationCreated, stepKey: step.Key,
                details: $"recipients={resolution.Value.Count}");

            return Result.Success();
        }

        var localeByUser = await RecipientLocalesAsync(resolution.Value, context, cancellationToken);
        var renderedByLocale = new Dictionary<string, (string Subject, string Body)>(StringComparer.Ordinal);

        foreach (var locale in localeByUser.Values.Distinct(StringComparer.Ordinal))
        {
            var rendered = await RenderFromTemplateAsync(step.TemplateCode, context, locale, cancellationToken);

            // One recipient's missing template must not silence the whole step. The en fallback inside the
            // renderer already covers the ordinary case; reaching here means there is no English template
            // either, which is the same failure the single-render version returned.
            if (rendered.IsFailure)
                return Result.Failure(rendered.FirstError);

            renderedByLocale[locale] = rendered.Value;
        }

        foreach (var userId in resolution.Value)
        {
            var (subject, body) = renderedByLocale[localeByUser[userId]];

            await notifier.NotifyAsync(
                userId, subject, body, WorkflowNotificationCategories.WorkflowStep, instance.Id,
                deepLink: WorkflowSourceLinks.For(instance), cancellationToken: cancellationToken);
        }

        Audit(instance, WorkflowAuditEventTypes.NotificationCreated, stepKey: step.Key,
            details: $"recipients={resolution.Value.Count}, locales={renderedByLocale.Count}");

        return Result.Success();
    }

    /// <summary>
    /// Each recipient's locale: their own preferred language when they have one, otherwise the instance's.
    ///
    /// <para>
    /// One query for the whole recipient set rather than one per person, and users who have no row or no
    /// preference simply do not appear in it — they take the instance locale, which is what they received
    /// before this task existed.
    /// </para>
    /// </summary>
    private async Task<Dictionary<Guid, string>> RecipientLocalesAsync(
        IReadOnlyCollection<Guid> userIds,
        Dictionary<string, string> context,
        CancellationToken cancellationToken)
    {
        var instanceLocale = NormaliseLocale(context.GetValueOrDefault("locale"));

        var preferences = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id) && u.PreferredLanguage != null)
            .Select(u => new { u.Id, u.PreferredLanguage })
            .ToListAsync(cancellationToken);

        var chosen = preferences.ToDictionary(p => p.Id, p => NormaliseLocale(p.PreferredLanguage));

        return userIds.Distinct().ToDictionary(
            id => id,
            id => chosen.GetValueOrDefault(id, instanceLocale));
    }

    /// <summary>The locale a template is rendered in when the instance names none (NTF-TPL rules).</summary>
    private const string DefaultTemplateLocale = "en";

    /// <summary>
    /// Renders subject/body from the published version of a template code, in the instance's locale
    /// (in-app channel, NTF-TPL rules).
    ///
    /// <para>
    /// <b>The locale used to be hard-coded to "en" (HIS-207).</b> The authoring surface takes a locale and
    /// stores it, so an administrator could author and publish an Arabic template through the supported
    /// command surface and nothing would ever render it. That contradicted the platform requirements
    /// directly: <b>NTF-TPL-001</b> — <i>"Templates MUST have stable code, version, channel, locale …"</i> —
    /// and §32, which makes <i>"Localization and language selection"</i> a responsibility of the notification
    /// platform. The requirements' own worked example is a template code whose <i>"Arabic equivalent is
    /// maintained as a separate localized template version."</i>
    /// </para>
    ///
    /// <para>
    /// <b>Where the locale comes from, and why there.</b> The instance context — the same free-form bag
    /// <c>deepLink</c> is read from a few lines up. The requirements list <i>"Locale and preferred language"</i>
    /// among the facts a workflow instance carries, and there is <b>no per-user preferred language anywhere
    /// in this system</b> to read instead: <c>AppUser</c> has none, and <c>WorkflowNotificationPreference</c>
    /// carries channel toggles only. Reading the context needs no new column, no migration and no new
    /// authoring surface; inventing a user preference would have been all three, and a different task.
    /// </para>
    ///
    /// <para>
    /// <b>Falling back rather than failing</b>: an instance that names a locale with no published template
    /// falls back to <c>en</c>, so adding a locale to a context never silently stops notifications that
    /// worked before. The failure message names both locales tried, because one that named only the fallback
    /// would send a reader looking for the wrong template.
    /// </para>
    /// </summary>
    private async Task<Result<(string Subject, string Body)>> RenderFromTemplateAsync(
        string templateCode,
        Dictionary<string, string> context,
        string requested,
        CancellationToken cancellationToken)
    {
        // HIS-230: the locale is now decided by the CALLER, per recipient, rather than read from the
        // instance context here. Everything below is HIS-207 unchanged, the en fallback included -- only
        // the source of "requested" moved, because a per-user preference cannot reach a context that was
        // serialised before the recipients were known.

        var version = await PublishedInAppVersionAsync(templateCode, requested, cancellationToken);

        if (version is null && requested != DefaultTemplateLocale)
            version = await PublishedInAppVersionAsync(templateCode, DefaultTemplateLocale, cancellationToken);

        if (version is null)
        {
            var tried = requested == DefaultTemplateLocale
                ? $"locale {DefaultTemplateLocale}"
                : $"locale {requested}, and none for {DefaultTemplateLocale} either";

            return Result.Failure<(string, string)>(Error.Conflict(
                "Workflow.TemplateNotPublished",
                $"No published in-app template exists for code '{templateCode}' ({tried})."));
        }

        // Only declared variables substitute (NTF-TPL-002); everything else stays literal.
        var allowed = context
            .Where(pair => version.AllowedVariables.Contains(pair.Key))
            .ToDictionary(pair => pair.Key, pair => pair.Value);

        return Result.Success((RenderTemplate(version.Subject, allowed), RenderTemplate(version.Body, allowed)));
    }

    private Task<WorkflowNotificationTemplateVersion?> PublishedInAppVersionAsync(
        string templateCode, string locale, CancellationToken cancellationToken) =>
        dbContext.WorkflowNotificationTemplates.AsNoTracking()
            .Where(t => t.Code == templateCode && t.Channel == WorkflowNotificationChannel.InApp && t.Locale == locale)
            .Join(dbContext.WorkflowNotificationTemplateVersions.AsNoTracking(),
                template => template.Id,
                v => v.TemplateId,
                (template, v) => v)
            .Where(v => v.Status == WorkflowTemplateStatus.Published)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>
    /// Matches how <see cref="WorkflowNotificationTemplate.Create"/> stores a locale — trimmed and
    /// lower-cased — so a context saying "AR" or " ar " finds the template an administrator authored.
    /// </summary>
    private static string NormaliseLocale(string? locale) =>
        string.IsNullOrWhiteSpace(locale) ? DefaultTemplateLocale : locale.Trim().ToLowerInvariant();

    private async Task NotifyInitiatorAsync(WorkflowInstance instance, string outcome, CancellationToken cancellationToken)
    {
        var definitionName = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .Where(d => d.Id == instance.WorkflowDefinitionId)
            .Select(d => d.Name)
            .FirstOrDefaultAsync(cancellationToken) ?? instance.DefinitionCode;

        await notifier.NotifyAsync(
            instance.InitiatorId,
            $"Workflow {outcome}",
            $"Your request '{definitionName}' was {outcome}.",
            WorkflowNotificationCategories.WorkflowOutcome,
            instance.Id,
            // The initiator's own request -- the record the outcome is about.
            deepLink: WorkflowSourceLinks.For(instance),
            cancellationToken: cancellationToken,
            keys: new NotificationKeys(
                "workflowOutcomeTitle", "workflowOutcomeBody",
                Text: new Dictionary<string, string?> { ["definition"] = definitionName },
                Values: new Dictionary<string, string?> { ["outcome"] = outcome }));
    }

    private async Task<Result<List<Guid>>> ResolveUsersAsync(
        WorkflowAssigneeSpec spec,
        WorkflowInstance instance,
        CancellationToken cancellationToken)
    {
        switch (spec.Resolver)
        {
            case WorkflowResolverTypes.Initiator:
                return Result.Success(new List<Guid> { instance.InitiatorId });

            case WorkflowResolverTypes.SpecificUser:
            {
                var exists = await dbContext.AppUsers.AsNoTracking()
                    .AnyAsync(u => u.Id == spec.UserId && u.IsActive, cancellationToken);
                return exists
                    ? Result.Success(new List<Guid> { spec.UserId!.Value })
                    : Result.Failure<List<Guid>>(Error.Conflict(
                        "Workflow.ResolverNoEligibleUser",
                        $"User '{spec.UserId}' is not an active user."));
            }

            case WorkflowResolverTypes.Role:
            {
                var users = await dbContext.AppUsers.AsNoTracking()
                    .Where(u => u.IsActive && u.Roles.Any(r => r.Name == spec.RoleName))
                    .Select(u => u.Id)
                    .ToListAsync(cancellationToken);
                return users.Count > 0
                    ? Result.Success(users)
                    : Result.Failure<List<Guid>>(Error.Conflict(
                        "Workflow.ResolverNoEligibleUser",
                        $"No active user holds the role '{spec.RoleName}'."));
            }

            case WorkflowResolverTypes.ContextUser:
            {
                var context = ReadContext(instance);
                if (!context.TryGetValue(spec.ContextKey!, out var rawUserId) || !Guid.TryParse(rawUserId, out var contextUserId))
                    return Result.Failure<List<Guid>>(Error.Conflict(
                        "Workflow.ResolverMissingContextUser",
                        $"Context key '{spec.ContextKey}' does not contain a user id."));

                var isActive = await dbContext.AppUsers.AsNoTracking()
                    .AnyAsync(u => u.Id == contextUserId && u.IsActive, cancellationToken);
                return isActive
                    ? Result.Success(new List<Guid> { contextUserId })
                    : Result.Failure<List<Guid>>(Error.Conflict(
                        "Workflow.ResolverNoEligibleUser",
                        $"User '{contextUserId}' from context key '{spec.ContextKey}' is not an active user."));
            }

            case WorkflowResolverTypes.DirectManager:
            {
                var context = ReadContext(instance);
                var employeeKey = spec.ContextKey ?? "employeeId";
                if (!context.TryGetValue(employeeKey, out var rawEmployeeId) || !Guid.TryParse(rawEmployeeId, out var employeeId))
                    return Result.Failure<List<Guid>>(Error.Conflict(
                        "Workflow.ResolverMissingContextUser",
                        $"Context key '{employeeKey}' does not contain an employee id."));

                var managerId = await dbContext.Employees.AsNoTracking()
                    .Where(e => e.Id == employeeId)
                    .Select(e => e.CurrentManagerId)
                    .FirstOrDefaultAsync(cancellationToken);
                if (managerId is null)
                    return Result.Failure<List<Guid>>(Error.Conflict(
                        "Workflow.ResolverNoEligibleUser",
                        $"Employee '{employeeId}' has no current manager in the organization data."));

                var managerUserId = await dbContext.Employees.AsNoTracking()
                    .Where(e => e.Id == managerId && e.IsActive)
                    .Select(e => e.AppUserId)
                    .FirstOrDefaultAsync(cancellationToken);
                if (managerUserId is null)
                    return Result.Failure<List<Guid>>(Error.Conflict(
                        "Workflow.ResolverNoEligibleUser",
                        $"The manager of employee '{employeeId}' has no linked app user account."));

                var managerActive = await dbContext.AppUsers.AsNoTracking()
                    .AnyAsync(u => u.Id == managerUserId && u.IsActive, cancellationToken);
                return managerActive
                    ? Result.Success(new List<Guid> { managerUserId.Value })
                    : Result.Failure<List<Guid>>(Error.Conflict(
                        "Workflow.ResolverNoEligibleUser",
                        $"The manager's app user account '{managerUserId}' is not active."));
            }

            default:
                return Result.Failure<List<Guid>>(Error.Conflict(
                    "Workflow.UnknownResolver", $"Resolver '{spec.Resolver}' is not supported."));
        }
    }

    private Result<bool> EvaluateCondition(WorkflowInstance instance, WorkflowGraphStep step)
    {
        var condition = step.Condition!;
        var context = ReadContext(instance);

        // Missing keys are an explicit failure — ambiguous truthiness is prohibited (spec §14).
        if (!context.TryGetValue(condition.Left, out var leftValue))
            return Result.Failure<bool>(Error.Conflict(
                "Workflow.MissingContextKey",
                $"Condition step '{step.Key}' references context key '{condition.Left}' which was not supplied."));

        var right = condition.Right;

        if (decimal.TryParse(leftValue, out var leftNumber) && decimal.TryParse(right, out var rightNumber))
        {
            return condition.Op switch
            {
                "Eq" => Result.Success(leftNumber == rightNumber),
                "Ne" => Result.Success(leftNumber != rightNumber),
                "Gt" => Result.Success(leftNumber > rightNumber),
                "Ge" => Result.Success(leftNumber >= rightNumber),
                "Lt" => Result.Success(leftNumber < rightNumber),
                "Le" => Result.Success(leftNumber <= rightNumber),
                _ => UnsupportedOp(step.Key, condition.Op),
            };
        }

        return condition.Op switch
        {
            "Eq" => Result.Success(string.Equals(leftValue, right, StringComparison.Ordinal)),
            "Ne" => Result.Success(!string.Equals(leftValue, right, StringComparison.Ordinal)),
            _ => Result.Failure<bool>(Error.Conflict(
                "Workflow.NonNumericComparison",
                $"Condition step '{step.Key}' uses op '{condition.Op}' but '{leftValue}' / '{right}' are not both numeric.")),
        };
    }

    private static Result<bool> UnsupportedOp(string stepKey, string op) =>
        Result.Failure<bool>(Error.Conflict("Workflow.UnsupportedConditionOp",
            $"Condition step '{stepKey}' uses unsupported op '{op}'."));

    private Result FailInstance(WorkflowInstance instance, string reason)
    {
        if (instance.IsActive)
        {
            instance.Fail(dateTimeProvider.UtcNow, reason);
            Audit(instance, WorkflowAuditEventTypes.WorkflowFailed, details: reason);
        }

        return Result.Failure(Error.Conflict("Workflow.RuntimeFailure", reason));
    }

    private void Audit(
        WorkflowInstance instance,
        string eventType,
        string? stepKey = null,
        Guid? taskId = null,
        Guid? actorId = null,
        string? details = null)
    {
        dbContext.WorkflowAuditEvents.Add(WorkflowAuditEvent.Create(
            instance.Id, eventType, instance.CorrelationId, dateTimeProvider.UtcNow,
            stepKey, taskId, actorId, details));
    }

    private static Dictionary<string, string> ReadContext(WorkflowInstance instance)
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(instance.ContextJson) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static string RenderTemplate(string template, Dictionary<string, string> context) =>
        Regex.Replace(template, @"\{\{\s*(\w+)\s*\}\}", match =>
            context.TryGetValue(match.Groups[1].Value, out var value) ? value : match.Value);
}
