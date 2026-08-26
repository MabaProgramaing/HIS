using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Workflows.Definitions.Commands.AddWorkflowStep;

/// <summary>Must load the definition with its steps included -- the generic repository's GetByIdAsync does
/// not eager-load child collections, and <see cref="WorkflowDefinition.AddStep"/> needs to see the real,
/// currently-persisted steps to enforce "no duplicate step order".</summary>
public sealed class AddWorkflowStepCommandHandler(IApplicationDbContext dbContext)
    : IRequestHandler<AddWorkflowStepCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddWorkflowStepCommand request, CancellationToken cancellationToken)
    {
        var definition = await dbContext.WorkflowDefinitions
            .Include("_steps")
            .FirstOrDefaultAsync(d => d.Id == request.WorkflowDefinitionId, cancellationToken);

        if (definition is null)
            return Result.Failure<Guid>(Error.NotFound("Workflow.DefinitionNotFound", $"Workflow definition '{request.WorkflowDefinitionId}' was not found."));

        if (definition.IsActive)
            return Result.Failure<Guid>(Error.Conflict("Workflow.DefinitionPublished", "Cannot add a step to a published workflow definition. Deactivate it and create a new definition instead."));

        if (definition.Steps.Any(s => s.StepOrder == request.StepOrder))
            return Result.Failure<Guid>(Error.Conflict("Workflow.StepOrderInUse", $"Step order {request.StepOrder} is already used by another step on this definition."));

        if (request.ApproverUserId is { } approverUserId && !await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == approverUserId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("Workflow.InvalidApprover", "The specified approver employee does not exist."));

        var step = definition.AddStep(
            request.StepOrder, request.Name, request.ApprovalMode, request.MinApprovalsRequired, request.ApproverSourceType,
            request.ApproverRoleCode, request.ApproverUserId, request.ManagerHierarchyLevel, request.SlaHours,
            request.ConditionJson, request.ConditionEffect);

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(step.Id);
    }
}
