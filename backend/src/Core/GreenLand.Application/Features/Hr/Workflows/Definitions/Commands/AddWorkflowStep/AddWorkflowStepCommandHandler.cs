using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Workflows.Definitions.Commands.AddWorkflowStep;

/// <summary>Loads the definition WITHOUT its steps (a plain, tracked load -- not <c>Include("_steps")</c>)
/// and independently checks for a duplicate step order via its own query, rather than relying on
/// <see cref="WorkflowDefinition.Steps"/> being populated.
/// <see cref="WorkflowDefinition.AddStep"/> still owns validating and constructing the child, but the
/// resulting <see cref="WorkflowStepDefinition"/> is explicitly added through the repository rather than
/// left for EF to discover by walking the "_steps" navigation on SaveChanges: every <c>AuditableEntity</c>
/// here gets its <c>Id</c> assigned client-side (<c>Guid.CreateVersion7()</c> in the base class), not by
/// the database, so an entity reached only via graph discovery -- never itself passed to <c>Add</c>/
/// <c>AddAsync</c> -- has a real-looking non-default key and EF's default heuristic assumes it already
/// exists, generating an UPDATE instead of an INSERT. That UPDATE naturally matches zero rows and throws
/// <c>DbUpdateConcurrencyException</c>. Explicitly adding it removes the ambiguity.</summary>
public sealed class AddWorkflowStepCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<AddWorkflowStepCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddWorkflowStepCommand request, CancellationToken cancellationToken)
    {
        var definition = await dbContext.WorkflowDefinitions
            .FirstOrDefaultAsync(d => d.Id == request.WorkflowDefinitionId, cancellationToken);

        if (definition is null)
            return Result.Failure<Guid>(Error.NotFound("Workflow.DefinitionNotFound", $"Workflow definition '{request.WorkflowDefinitionId}' was not found."));

        if (definition.IsActive)
            return Result.Failure<Guid>(Error.Conflict("Workflow.DefinitionPublished", "Cannot add a step to a published workflow definition. Deactivate it and create a new definition instead."));

        var stepOrderTaken = await dbContext.WorkflowStepDefinitions.AsNoTracking()
            .AnyAsync(s => s.WorkflowDefinitionId == definition.Id && s.StepOrder == request.StepOrder, cancellationToken);

        if (stepOrderTaken)
            return Result.Failure<Guid>(Error.Conflict("Workflow.StepOrderInUse", $"Step order {request.StepOrder} is already used by another step on this definition."));

        if (request.ApproverUserId is { } approverUserId && !await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == approverUserId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("Workflow.InvalidApprover", "The specified approver employee does not exist."));

        var step = definition.AddStep(
            request.StepOrder, request.Name, request.ApprovalMode, request.MinApprovalsRequired, request.ApproverSourceType,
            request.ApproverRoleCode, request.ApproverUserId, request.ManagerHierarchyLevel, request.SlaHours,
            request.ConditionJson, request.ConditionEffect);

        await unitOfWork.Repository<WorkflowStepDefinition>().AddAsync(step, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(step.Id);
    }
}
