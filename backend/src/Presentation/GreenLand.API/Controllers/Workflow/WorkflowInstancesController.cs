using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Workflow.Instances.Commands.CancelWorkflowInstance;
using GreenLand.Application.Features.Workflow.Instances.Commands.StartWorkflow;
using GreenLand.Application.Features.Workflow.Instances.Queries.GetWorkflowInstance;
using GreenLand.Application.Features.Workflow.Instances.Queries.GetWorkflowTimeline;
using GreenLand.Application.Features.Workflow.Instances.Queries.ListWorkflowInstances;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Workflow;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/workflow/instances")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class WorkflowInstancesController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? definitionCode,
        [FromQuery] WorkflowInstanceStatus? status,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListWorkflowInstancesQuery(
            definitionCode, status,
            pageNumber == 0 ? 1 : pageNumber,
            pageSize == 0 ? 25 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetWorkflowInstanceQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/timeline")]
    public async Task<IActionResult> GetTimeline(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetWorkflowTimelineQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Start(StartWorkflowCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CancelWorkflowInstanceRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelWorkflowInstanceCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record CancelWorkflowInstanceRequest(string Reason);
