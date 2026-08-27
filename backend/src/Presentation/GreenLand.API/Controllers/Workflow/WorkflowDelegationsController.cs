using GreenLand.API.Extensions;
using GreenLand.Application.Features.Workflow.Delegations.Commands.CreateWorkflowDelegation;
using GreenLand.Application.Features.Workflow.Delegations.Commands.RevokeWorkflowDelegation;
using GreenLand.Application.Features.Workflow.Delegations.Queries.ListMyWorkflowDelegations;
using GreenLand.Application.Features.Workflow.Delegations.Queries.ListWorkflowAssignableUsers;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Workflow;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/workflow/delegations")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class WorkflowDelegationsController(ISender sender) : ControllerBase
{
    [HttpGet("mine")]
    public async Task<IActionResult> ListMine(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListMyWorkflowDelegationsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("assignable-users")]
    public async Task<IActionResult> ListAssignableUsers(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListWorkflowAssignableUsersQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateWorkflowDelegationCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/revoke")]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RevokeWorkflowDelegationCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
