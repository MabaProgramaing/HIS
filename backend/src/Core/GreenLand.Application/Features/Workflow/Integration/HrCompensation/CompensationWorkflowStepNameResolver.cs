using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Integration.HrCompensation;

/// <summary>
/// The shared workflow platform has no normalized step-definition table to join against (steps live inside
/// each definition version's JSON graph) -- unlike the removed HR-local engine, whose
/// <c>WorkflowStepDefinition</c> rows made "which step is this instance on, by name" a plain SQL join. This
/// resolver batches the handful of distinct definition versions a page of pending requests could be on,
/// parses each graph once, and looks up <see cref="WorkflowInstance.CurrentStepKey"/> against it -- used by
/// every HR read model that shows a compensation request's current approval stage.
/// </summary>
public static class CompensationWorkflowStepNameResolver
{
    public static async Task<Dictionary<Guid, string>> ResolveAsync(
        IApplicationDbContext dbContext, IReadOnlyCollection<Guid> pendingRequestIds, CancellationToken cancellationToken)
    {
        if (pendingRequestIds.Count == 0)
            return [];

        var sourceEntityIds = pendingRequestIds.Select(id => id.ToString()).ToList();

        var instances = await dbContext.PlatformWorkflowInstances.AsNoTracking()
            .Where(i => i.DefinitionCode == HrCompensationWorkflowCodes.DefinitionCode
                && sourceEntityIds.Contains(i.SourceEntityId)
                && (i.Status == WorkflowInstanceStatus.Running || i.Status == WorkflowInstanceStatus.Waiting))
            .Select(i => new { i.SourceEntityId, i.WorkflowDefinitionVersionId, i.CurrentStepKey })
            .ToListAsync(cancellationToken);

        if (instances.Count == 0)
            return [];

        var versionIds = instances.Select(i => i.WorkflowDefinitionVersionId).Distinct().ToList();
        var stepsJsonByVersionId = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
            .Where(v => versionIds.Contains(v.Id))
            .Select(v => new { v.Id, v.StepsJson })
            .ToDictionaryAsync(v => v.Id, v => v.StepsJson, cancellationToken);

        var graphByVersionId = new Dictionary<Guid, WorkflowGraph>();
        foreach (var (versionId, stepsJson) in stepsJsonByVersionId)
        {
            if (WorkflowGraphParser.TryParse(stepsJson, out var graph, out _))
                graphByVersionId[versionId] = graph!;
        }

        var result = new Dictionary<Guid, string>();
        foreach (var instance in instances)
        {
            if (!Guid.TryParse(instance.SourceEntityId, out var requestId) || instance.CurrentStepKey is null)
                continue;

            var stepName = graphByVersionId.TryGetValue(instance.WorkflowDefinitionVersionId, out var graph)
                && graph.Steps.TryGetValue(instance.CurrentStepKey, out var step) && step.Name is not null
                    ? step.Name
                    : instance.CurrentStepKey;

            result[requestId] = stepName;
        }

        return result;
    }
}
