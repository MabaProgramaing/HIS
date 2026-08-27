using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Workflow.Tasks.Commands.CompleteWorkflowTask;
using GreenLand.Application.Features.Workflow.Tasks.Commands.DecideWorkflowTask;
using GreenLand.Application.Features.Workflow.Tasks.Queries.ListMyWorkflowTasks;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Workflow;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/workflow/tasks")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class WorkflowTasksController(ISender sender) : ControllerBase
{
    [HttpGet("mine")]
    public async Task<IActionResult> ListMine(
        [FromQuery] WorkflowTaskStatus? status,
        [FromQuery] WorkflowTaskType? taskType,
        [FromQuery] bool overdueOnly,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListMyWorkflowTasksQuery(
            status, taskType, overdueOnly,
            pageNumber == 0 ? 1 : pageNumber,
            pageSize == 0 ? 25 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/approve")]
    [Idempotent]
    public async Task<IActionResult> Approve(Guid id, [FromBody] WorkflowTaskCommentRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new DecideWorkflowTaskCommand(id, WorkflowDecision.Approved, request.Comment), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/reject")]
    [Idempotent]
    public async Task<IActionResult> Reject(Guid id, [FromBody] WorkflowTaskCommentRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new DecideWorkflowTaskCommand(id, WorkflowDecision.Rejected, request.Comment), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/complete")]
    [Idempotent]
    public async Task<IActionResult> Complete(Guid id, [FromBody] WorkflowTaskCommentRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompleteWorkflowTaskCommand(id, request.Comment), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record WorkflowTaskCommentRequest(string? Comment);
