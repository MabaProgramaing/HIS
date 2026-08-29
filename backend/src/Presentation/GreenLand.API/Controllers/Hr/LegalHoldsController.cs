using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.LegalHolds.Commands.LiftLegalHold;
using GreenLand.Application.Features.Hr.LegalHolds.Commands.PlaceLegalHold;
using GreenLand.Application.Features.Hr.LegalHolds.Queries.ListLegalHolds;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/legal-holds")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class LegalHoldsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid? employeeId, [FromQuery] bool includeLifted, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListLegalHoldsQuery(employeeId, includeLifted), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Place(PlaceLegalHoldCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/lift")]
    [Idempotent]
    public async Task<IActionResult> Lift(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new LiftLegalHoldCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
