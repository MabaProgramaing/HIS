using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.DecideWorkflowStep;
using GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.DelegateWorkflowApprovals;
using GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.EvaluateSlaBreaches;
using GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.ReassignWorkflowStep;
using GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.RevokeWorkflowDelegation;
using GreenLand.Application.Features.Hr.Workflows.Runtime.Queries.ListMyPendingWorkflowApprovals;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>The Generic Workflow Engine's runtime surface (spec §100) -- deciding steps, self-service
/// delegation, admin reassignment, and SLA evaluation. See <c>WorkflowDefinitionsController</c> for the
/// admin CRUD side.</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/workflows")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class WorkflowInstancesController(ISender sender) : ControllerBase
{
    public sealed record DecideRequest(WorkflowStepDecisionType Decision, string? Comments);

    public sealed record DelegateRequest(Guid DelegateEmployeeId, DateOnly StartDate, DateOnly EndDate, string? Reason);

    public sealed record ReassignRequest(Guid NewApproverEmployeeId, string? Reason);

    [HttpGet("my-pending-approvals")]
    public async Task<IActionResult> ListMyPendingApprovals(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListMyPendingWorkflowApprovalsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("instances/{workflowInstanceId:guid}/decide")]
    public async Task<IActionResult> Decide(Guid workflowInstanceId, [FromBody] DecideRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DecideWorkflowStepCommand(workflowInstanceId, request.Decision, request.Comments), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("delegations")]
    [Idempotent]
    public async Task<IActionResult> Delegate([FromBody] DelegateRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new DelegateWorkflowApprovalsCommand(request.DelegateEmployeeId, request.StartDate, request.EndDate, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpDelete("delegations/{delegationId:guid}")]
    public async Task<IActionResult> RevokeDelegation(Guid delegationId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RevokeWorkflowDelegationCommand(delegationId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("steps/{stepInstanceId:guid}/reassign")]
    public async Task<IActionResult> ReassignStep(Guid stepInstanceId, [FromBody] ReassignRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReassignWorkflowStepCommand(stepInstanceId, request.NewApproverEmployeeId, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("evaluate-sla-breaches")]
    public async Task<IActionResult> EvaluateSlaBreaches(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EvaluateSlaBreachesCommand(), cancellationToken);
        return result.ToActionResult(this);
    }
}
