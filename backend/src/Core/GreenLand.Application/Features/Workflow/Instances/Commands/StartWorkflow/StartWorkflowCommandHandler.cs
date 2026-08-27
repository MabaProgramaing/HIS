using System.Text.Json;
using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Instances.Commands.StartWorkflow;

public sealed class StartWorkflowCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider,
    WorkflowEngine engine)
    : IRequestHandler<StartWorkflowCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(StartWorkflowCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var code = request.DefinitionCode.Trim().ToLowerInvariant();

        var definition = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Code == code && !d.IsArchived, cancellationToken);
        if (definition is null)
            return Result.Failure<Guid>(Error.NotFound(
                "WorkflowDefinition.NotFound", $"No workflow definition with code '{code}' exists."));

        var publishedVersion = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.WorkflowDefinitionId == definition.Id && v.Status == WorkflowDefinitionVersionStatus.Published,
                cancellationToken);
        if (publishedVersion is null)
            return Result.Failure<Guid>(Error.Conflict(
                "WorkflowDefinition.NotPublished", $"Workflow '{code}' has no published version."));

        // Idempotent start (SWF duplicate-trigger protection): return the existing active instance.
        var activeBusinessKey = WorkflowInstance.BuildActiveBusinessKey(
            code, definition.SourceModule, request.SourceEntityId.Trim(), request.BusinessKey.Trim());
        var existingId = await dbContext.PlatformWorkflowInstances.AsNoTracking()
            .Where(i => i.ActiveBusinessKey == activeBusinessKey)
            .Select(i => (Guid?)i.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (existingId is not null)
            return Result.Success(existingId.Value);

        if (!WorkflowGraphParser.TryParse(publishedVersion.StepsJson, out var graph, out var parseErrors))
            return Result.Failure<Guid>(Error.Conflict(
                "Workflow.CorruptPublishedGraph",
                $"The published graph for '{code}' failed to parse: {string.Join(" ", parseErrors)}"));

        var contextJson = JsonSerializer.Serialize(request.Context ?? []);

        var instance = WorkflowInstance.Create(
            definition.Id, publishedVersion.Id, code,
            definition.SourceModule, definition.EntityType, request.SourceEntityId,
            request.BusinessKey, contextJson, currentUser.UserId.Value, dateTimeProvider.UtcNow);
        await unitOfWork.Repository<WorkflowInstance>().AddAsync(instance, cancellationToken);

        dbContext.WorkflowAuditEvents.Add(WorkflowAuditEvent.Create(
            instance.Id, WorkflowAuditEventTypes.WorkflowStarted, instance.CorrelationId, dateTimeProvider.UtcNow,
            actorId: currentUser.UserId,
            details: $"definition={code} v{publishedVersion.VersionNumber}; source={definition.SourceModule}/{definition.EntityType}/{request.SourceEntityId}"));

        var runResult = await engine.RunAsync(instance, graph!, graph!.Start, cancellationToken);
        if (runResult.IsFailure)
            return Result.Failure<Guid>(runResult.FirstError);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(instance.Id);
    }
}
