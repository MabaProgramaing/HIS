using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Workflows.Definitions.Commands.ActivateWorkflowDefinition;
using GreenLand.Application.Features.Hr.Workflows.Definitions.Commands.AddWorkflowStep;
using GreenLand.Application.Features.Hr.Workflows.Definitions.Commands.CreateWorkflowDefinition;
using GreenLand.Application.Features.Hr.Workflows.Definitions.Commands.DeactivateWorkflowDefinition;
using GreenLand.Application.Features.Hr.Workflows.Definitions.Commands.RemoveWorkflowStep;
using GreenLand.Application.Features.Hr.Workflows.Definitions.Queries.GetWorkflowDefinitionById;
using GreenLand.Application.Features.Hr.Workflows.Definitions.Queries.ListWorkflowDefinitions;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>
/// Admin CRUD for the Generic Workflow Engine's <see cref="WorkflowDefinition"/> configuration (spec §100).
/// See <c>WorkflowInstancesController</c> for the runtime side (decide/delegate/reassign/SLA evaluation).
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/workflow-definitions")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class WorkflowDefinitionsController(ISender sender) : ControllerBase
{
    public sealed record AddStepRequest(
        int StepOrder,
        string Name,
        WorkflowApprovalMode ApprovalMode,
        int MinApprovalsRequired,
        WorkflowApproverSourceType ApproverSourceType,
        string? ApproverRoleCode,
        Guid? ApproverUserId,
        int? ManagerHierarchyLevel,
        int? SlaHours,
        string? ConditionJson,
        WorkflowStepConditionEffect ConditionEffect);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? entityType, [FromQuery] bool? isActive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListWorkflowDefinitionsQuery(entityType, isActive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetWorkflowDefinitionByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateWorkflowDefinitionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/steps")]
    public async Task<IActionResult> AddStep(Guid id, [FromBody] AddStepRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new AddWorkflowStepCommand(
                id, request.StepOrder, request.Name, request.ApprovalMode, request.MinApprovalsRequired, request.ApproverSourceType,
                request.ApproverRoleCode, request.ApproverUserId, request.ManagerHierarchyLevel, request.SlaHours,
                request.ConditionJson, request.ConditionEffect),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpDelete("{id:guid}/steps/{stepId:guid}")]
    public async Task<IActionResult> RemoveStep(Guid id, Guid stepId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RemoveWorkflowStepCommand(id, stepId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/activate")]
    public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ActivateWorkflowDefinitionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeactivateWorkflowDefinitionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
