using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.SchedulingPolicies.Commands.CreateSchedulingPolicy;
using GreenLand.Application.Features.Hr.SchedulingPolicies.Commands.ReviseSchedulingPolicy;
using GreenLand.Application.Features.Hr.SchedulingPolicies.Commands.SetSchedulingPolicyActive;
using GreenLand.Application.Features.Hr.SchedulingPolicies.Queries.ListSchedulingPolicies;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/scheduling-policies")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class SchedulingPoliciesController(ISender sender) : ControllerBase
{
    public sealed record SetActiveRequest(bool IsActive);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid? facilityId, [FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListSchedulingPoliciesQuery(facilityId, includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateSchedulingPolicyCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/revise")]
    [Idempotent]
    public async Task<IActionResult> Revise(Guid id, [FromBody] ReviseSchedulingPolicyCommand command, CancellationToken cancellationToken)
    {
        if (id != command.PreviousPolicyId)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetSchedulingPolicyActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}
