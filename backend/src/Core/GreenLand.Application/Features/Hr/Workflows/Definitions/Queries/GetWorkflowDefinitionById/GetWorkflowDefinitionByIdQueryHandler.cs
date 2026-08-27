using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Workflows.Definitions.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Workflows.Definitions.Queries.GetWorkflowDefinitionById;

public sealed class GetWorkflowDefinitionByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetWorkflowDefinitionByIdQuery, Result<WorkflowDefinitionDto>>
{
    public async Task<Result<WorkflowDefinitionDto>> Handle(GetWorkflowDefinitionByIdQuery request, CancellationToken cancellationToken)
    {
        var definition = await dbContext.WorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (definition is null)
            return Result.Failure<WorkflowDefinitionDto>(Error.NotFound("Workflow.DefinitionNotFound", $"Workflow definition '{request.Id}' was not found."));

        var steps = await dbContext.WorkflowStepDefinitions.AsNoTracking()
            .Where(s => s.WorkflowDefinitionId == definition.Id)
            .OrderBy(s => s.StepOrder)
            .Select(s => new WorkflowStepDefinitionDto(
                s.Id, s.StepOrder, s.Name, s.ApprovalMode.ToString(), s.MinApprovalsRequired, s.ApproverSourceType.ToString(),
                s.ApproverRoleCode, s.ApproverUserId, s.ManagerHierarchyLevel, s.SlaHours, s.ConditionJson, s.ConditionEffect.ToString()))
            .ToListAsync(cancellationToken);

        return Result.Success(new WorkflowDefinitionDto(
            definition.Id, definition.Key, definition.Name, definition.Description, definition.EntityType, definition.IsActive, definition.CreatedAt, steps));
    }
}
