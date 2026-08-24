using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Rostering.Commands.CreateRosterRequirement;
using GreenLand.Application.Features.Hr.Rostering.Commands.SetRosterRequirementActive;
using GreenLand.Application.Features.Hr.Rostering.Queries.ListRosterRequirements;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/roster-requirements")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class RosterRequirementsController(ISender sender) : ControllerBase
{
    public sealed record SetActiveRequest(bool IsActive);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid? orgUnitId, [FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListRosterRequirementsQuery(orgUnitId, includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateRosterRequirementCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetRosterRequirementActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}
