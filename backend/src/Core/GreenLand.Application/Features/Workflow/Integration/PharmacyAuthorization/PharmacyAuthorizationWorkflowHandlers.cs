using System.Globalization;
using System.Text.Json;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.Events;
using GreenLand.Domain.Events.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.PharmacyAuthorization;

/// <summary>
/// Starts the platform instance for a submitted pharmacy authorization request (spec §3.2, §3.3;
/// HIS-085). Best-effort, like every other module's start seam: where no definition for the kind is
/// published, the request stays Submitted and a pharmacy manager decides it in the module. A
/// hospital that has not configured the committee workflow yet still has to be able to give a
/// patient a non-formulary medicine.
///
/// The context carries ids and the facts a routing rule is set against — kind, restriction, whether
/// an override has already been taken — and <em>not</em> the clinical narrative. Routing rules read
/// context; a paragraph about one patient's failed first-line is not a routing fact, and copying it
/// into the platform would put clinical detail in a second place where it has to be governed again.
/// </summary>
public sealed class StartPharmacyAuthorizationWorkflowHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    ICorrelationContext correlation,
    IDateTimeProvider clock,
    WorkflowEngine engine,
    ILogger<StartPharmacyAuthorizationWorkflowHandler> logger)
    : INotificationHandler<DomainEventNotification<PharmacyAuthorizationRequestedDomainEvent>>
{
    public async Task Handle(
        DomainEventNotification<PharmacyAuthorizationRequestedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        if (currentUser.UserId is not { } requesterId)
            return;

        if (!Enum.TryParse<PharmacyAuthorizationKind>(e.Kind, out var kind))
            return;

        var definitionCode = PharmacyAuthorizationWorkflowCodes.DefinitionCodeFor(kind);

        var definition = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Code == definitionCode && !d.IsArchived, cancellationToken);

        if (definition is null)
            return;

        var publishedVersion = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.WorkflowDefinitionId == definition.Id && v.Status == WorkflowDefinitionVersionStatus.Published,
                cancellationToken);

        if (publishedVersion is null)
            return;

        var request = await dbContext.PharmacyAuthorizationRequests
            .FirstOrDefaultAsync(r => r.Id == e.RequestId, cancellationToken);

        if (request is null)
            return;

        var sourceEntityId = e.RequestId.ToString();

        // The business key includes the version, so a resubmission after a return starts its own
        // instance rather than being refused as a duplicate of the one that was returned.
        var businessKey = $"{sourceEntityId}:v{e.RequestVersion}";

        var activeBusinessKey = WorkflowInstance.BuildActiveBusinessKey(
            definitionCode, PharmacyAuthorizationWorkflowCodes.SourceModule, sourceEntityId, businessKey);

        if (await dbContext.PlatformWorkflowInstances.AsNoTracking()
                .AnyAsync(i => i.ActiveBusinessKey == activeBusinessKey, cancellationToken))
        {
            return;
        }

        if (!WorkflowGraphParser.TryParse(publishedVersion.StepsJson, out var graph, out var parseErrors))
        {
            logger.LogError(
                "The published {Code} graph failed to parse: {Errors}", definitionCode, string.Join(" ", parseErrors));
            return;
        }

        var contextJson = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["pharmacyAuthorizationRequestId"] = sourceEntityId,
            ["kind"] = e.Kind,
            ["requestVersion"] = e.RequestVersion.ToString(CultureInfo.InvariantCulture),
            ["medicationConceptId"] = e.MedicationConceptId?.ToString() ?? string.Empty,
            ["pharmacyOrderId"] = e.PharmacyOrderId?.ToString() ?? string.Empty,
            ["patientId"] = e.PatientId?.ToString() ?? string.Empty,
            ["pharmacyLocationId"] = e.PharmacyLocationId?.ToString() ?? string.Empty,
            ["requestedFormularyStatus"] = request.RequestedFormularyStatus?.ToString() ?? string.Empty,
            ["wasEmergencyOverride"] = request.WasEmergencyOverride ? "true" : "false",
            ["requesterUserId"] = requesterId.ToString(),
        });

        var instance = WorkflowInstance.Create(
            definition.Id, publishedVersion.Id, definitionCode,
            PharmacyAuthorizationWorkflowCodes.SourceModule, PharmacyAuthorizationWorkflowCodes.EntityType,
            sourceEntityId, businessKey, contextJson, requesterId, clock.UtcNow);

        dbContext.PlatformWorkflowInstances.Add(instance);

        try
        {
            request.MarkPendingExternalApproval(instance.Id, correlation.CorrelationId.ToString(), clock.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            logger.LogWarning(
                "Pharmacy authorization {RequestId} could not be marked pending external approval: {Error}", e.RequestId, ex.Message);
            return;
        }

        var runResult = await engine.RunAsync(instance, graph!, graph!.Start, cancellationToken);

        if (runResult.IsFailure)
        {
            logger.LogWarning(
                "The {Code} workflow for pharmacy authorization {RequestId} failed to start: {Error}",
                definitionCode, e.RequestId, runResult.FirstError.Message);
            return;
        }

        // The first open task is the one a pharmacist deep-links to.
        var taskId = await dbContext.WorkflowTasks.AsNoTracking()
            .Where(t => t.WorkflowInstanceId == instance.Id)
            .Select(t => (Guid?)t.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (taskId is { } linked)
            request.LinkTask(linked);

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>
/// Applies a terminal workflow outcome back to the request (spec §3.2, §4.2; HIS-085).
///
/// Two guards, both of which matter. The <see cref="IInboxGuard"/> keyed on instance + task makes a
/// re-delivered completion a no-op rather than a second decision. The request's own version check
/// throws away an outcome for a version that has since been rewritten: an approval of the request as
/// it was two revisions ago decided a question nobody is asking, and applying it would authorize
/// something nobody approved.
///
/// A technical failure here is logged for reconciliation, never rolled back onto the platform, which
/// has already completed its instance (spec §44).
/// </summary>
public sealed class ApplyPharmacyAuthorizationOutcomeHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInboxGuard inbox,
    IDateTimeProvider clock,
    ILogger<ApplyPharmacyAuthorizationOutcomeHandler> logger)
    :
    INotificationHandler<DomainEventNotification<WorkflowInstanceCompletedDomainEvent>>,
    INotificationHandler<DomainEventNotification<WorkflowInstanceRejectedDomainEvent>>
{
    public Task Handle(
        DomainEventNotification<WorkflowInstanceCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        return PharmacyAuthorizationWorkflowCodes.AllDefinitionCodes.Contains(e.DefinitionCode)
            ? ApplyAsync(e.WorkflowInstanceId, e.SourceEntityId, approved: true, reason: null, cancellationToken)
            : Task.CompletedTask;
    }

    public Task Handle(
        DomainEventNotification<WorkflowInstanceRejectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        return PharmacyAuthorizationWorkflowCodes.AllDefinitionCodes.Contains(e.DefinitionCode)
            ? ApplyAsync(e.WorkflowInstanceId, e.SourceEntityId, approved: false, reason: e.Reason, cancellationToken)
            : Task.CompletedTask;
    }

    private async Task ApplyAsync(
        Guid workflowInstanceId, string sourceEntityId, bool approved, string? reason, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(sourceEntityId, out var requestId))
            return;

        var request = await dbContext.PharmacyAuthorizationRequests
            .FirstOrDefaultAsync(r => r.Id == requestId, cancellationToken);

        if (request is null)
            return;

        var messageId = PharmacyAuthorizationWorkflowCodes.InboxKey(workflowInstanceId, request.WorkflowTaskId);

        if (await inbox.AlreadyProcessedAsync(messageId, PharmacyAuthorizationWorkflowCodes.InboxSource, cancellationToken))
            return;

        // The instance that is reporting has to be the one this request is waiting on, and the
        // version it was started for has to be the version the request is still on.
        if (request.WorkflowInstanceId != workflowInstanceId
            || request.WorkflowRequestVersion is not { } startedVersion
            || !request.AcceptsOutcomeFor(startedVersion))
        {
            logger.LogInformation(
                "A {Outcome} outcome for pharmacy authorization {RequestId} was ignored as stale: instance {InstanceId}, request version {Version}, status {Status}.",
                approved ? "approved" : "rejected", requestId, workflowInstanceId, request.RequestVersion, request.Status);

            await inbox.MarkProcessedAsync(
                messageId, PharmacyAuthorizationWorkflowCodes.InboxSource,
                PharmacyAuthorizationWorkflowCodes.InboxMessageType, "ignored-stale", cancellationToken);

            await unitOfWork.SaveChangesAsync(cancellationToken);
            return;
        }

        try
        {
            if (approved)
                request.Approve(clock.UtcNow, null, reason);
            else
                request.Reject(clock.UtcNow, null, reason);

            await inbox.MarkProcessedAsync(
                messageId, PharmacyAuthorizationWorkflowCodes.InboxSource,
                PharmacyAuthorizationWorkflowCodes.InboxMessageType, approved ? "approved" : "rejected", cancellationToken);

            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            logger.LogWarning(
                "Applying the {Outcome} workflow outcome for pharmacy authorization {RequestId} was refused by its own state machine: {Error}",
                approved ? "approved" : "rejected", requestId, exception.Message);
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Applying the workflow outcome for pharmacy authorization {RequestId} failed technically; reconcile it manually.",
                requestId);
        }
    }
}

/// <summary>
/// An approved formulary change becomes a formulary decision (spec §6). Pharmacy records the
/// committee's answer against the entry itself, so the catalogue reflects the decision rather than
/// the request that asked for it.
///
/// Only the status the request asked for is carried across. Anything finer — restrictions, review
/// dates, the decision reference — is the formulary editor's, because a committee routinely approves
/// "add it, restricted to ID" and the restriction detail is not in the request.
/// </summary>
public sealed class ApprovedFormularyChangeProjector(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider clock,
    ILogger<ApprovedFormularyChangeProjector> logger)
    : INotificationHandler<DomainEventNotification<PharmacyAuthorizationDecidedDomainEvent>>
{
    public async Task Handle(
        DomainEventNotification<PharmacyAuthorizationDecidedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        if (!e.Approved
            || e.Kind != PharmacyAuthorizationKind.FormularyChange.ToString()
            || e.MedicationConceptId is not { } conceptId
            || !Enum.TryParse<FormularyStatus>(e.RequestedFormularyStatus, out var status))
        {
            return;
        }

        try
        {
            var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

            var current = await dbContext.FormularyEntries
                .Where(f => f.MedicationConceptId == conceptId)
                .OrderByDescending(f => f.Version)
                .FirstOrDefaultAsync(cancellationToken);

            // Superseding is the formulary editor's own shape: the standing entry is closed the day
            // before the new one starts, and the decision becomes the next version.
            var reference = $"Authorization request {e.RequestId}";
            var requiresApproval = status is FormularyStatus.Restricted;

            var entry = current is null
                ? FormularyEntry.Create(conceptId, status, today, requiresApproval, decisionReference: reference, decidedOn: today)
                : current.SupersedeWith(status, today, requiresApproval, null, reference, null, null, today);

            dbContext.FormularyEntries.Add(entry);

            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Recording the approved formulary change for concept {ConceptId} failed; record it in the formulary editor.",
                conceptId);
        }
    }
}
