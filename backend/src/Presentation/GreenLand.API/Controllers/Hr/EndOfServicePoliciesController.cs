using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.EndOfServicePolicies.Commands.CreateEndOfServicePolicy;
using GreenLand.Application.Features.Hr.EndOfServicePolicies.Commands.ReviseEndOfServicePolicy;
using GreenLand.Application.Features.Hr.EndOfServicePolicies.Commands.SetEndOfServicePolicyActive;
using GreenLand.Application.Features.Hr.EndOfServicePolicies.Queries.ListEndOfServicePolicies;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/end-of-service-policies")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class EndOfServicePoliciesController(ISender sender) : ControllerBase
{
    public sealed record SetActiveRequest(bool IsActive);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid? facilityId, [FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListEndOfServicePoliciesQuery(facilityId, includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateEndOfServicePolicyCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/revise")]
    [Idempotent]
    public async Task<IActionResult> Revise(Guid id, [FromBody] ReviseEndOfServicePolicyCommand command, CancellationToken cancellationToken)
    {
        if (id != command.PreviousPolicyId)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetEndOfServicePolicyActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}
