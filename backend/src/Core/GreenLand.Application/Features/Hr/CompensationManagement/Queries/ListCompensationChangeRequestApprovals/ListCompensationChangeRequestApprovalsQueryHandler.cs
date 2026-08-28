using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CompensationManagement.DTOs;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Application.Features.Workflow.Integration.HrCompensation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Queries.ListCompensationChangeRequestApprovals;

/// <summary>
/// Resolves every shared-platform WorkflowInstance ever started for this request (a resubmission after
/// Returned-for-modification starts a fresh instance, so history can span more than one) and projects their
/// <c>WorkflowApprovalDecision</c> rows into the same <see cref="CompensationChangeRequestApprovalDto"/>
/// shape the existing frontend already consumes. A request with no instance yet (still Draft) or whose
/// manager was never routable simply yields an empty list.
/// </summary>
public sealed class ListCompensationChangeRequestApprovalsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCompensationChangeRequestApprovalsQuery, Result<List<CompensationChangeRequestApprovalDto>>>
{
    public async Task<Result<List<CompensationChangeRequestApprovalDto>>> Handle(ListCompensationChangeRequestApprovalsQuery request, CancellationToken cancellationToken)
    {
        var sourceEntityId = request.CompensationChangeRequestId.ToString();

        var instances = await dbContext.PlatformWorkflowInstances.AsNoTracking()
            .Where(i => i.DefinitionCode == HrCompensationWorkflowCodes.DefinitionCode && i.SourceEntityId == sourceEntityId)
            .Select(i => new { i.Id, i.WorkflowDefinitionVersionId })
            .ToListAsync(cancellationToken);

        if (instances.Count == 0)
            return Result.Success(new List<CompensationChangeRequestApprovalDto>());

        var instanceIds = instances.Select(i => i.Id).ToList();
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

        var versionIdByInstanceId = instances.ToDictionary(i => i.Id, i => i.WorkflowDefinitionVersionId);

        var decisions = await dbContext.WorkflowApprovalDecisions.AsNoTracking()
            .Where(d => instanceIds.Contains(d.WorkflowInstanceId))
            .ToListAsync(cancellationToken);

        var actorIds = decisions.Select(d => d.ActorId).Distinct().ToList();
        var approverEmployeeByUserId = await dbContext.Employees.AsNoTracking()
            .Where(e => e.AppUserId != null && actorIds.Contains(e.AppUserId!.Value))
            .Select(e => new { UserId = e.AppUserId!.Value, e.Id, Name = e.Name.FirstName + " " + e.Name.LastName })
            .ToDictionaryAsync(e => e.UserId, cancellationToken);

        var items = decisions
            .OrderBy(d => d.DecidedAt)
            .Select(d =>
            {
                var stepName = versionIdByInstanceId.TryGetValue(d.WorkflowInstanceId, out var versionId)
                    && graphByVersionId.TryGetValue(versionId, out var graph)
                    && graph.Steps.TryGetValue(d.StepKey, out var step) && step.Name is not null
                        ? step.Name
                        : d.StepKey;

                var approver = approverEmployeeByUserId.GetValueOrDefault(d.ActorId);

                return new CompensationChangeRequestApprovalDto(
                    d.Id, request.CompensationChangeRequestId, stepName, approver?.Id ?? Guid.Empty,
                    approver?.Name ?? "Unknown", d.Decision.ToString(), d.Comment, d.DecidedAt);
            })
            .ToList();

        return Result.Success(items);
    }
}
