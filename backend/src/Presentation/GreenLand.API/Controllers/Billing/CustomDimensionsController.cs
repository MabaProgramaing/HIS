using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.CustomDimensions.Commands.CreateCustomDimension;
using GreenLand.Application.Features.Billing.CustomDimensions.Commands.SetCustomDimensionActive;
using GreenLand.Application.Features.Billing.CustomDimensions.Queries.ListCustomDimensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Manages the custom dimension GL accounting dimension (spec §7) -- the spec's own catch-all custom dimension slot.
/// A Journal Entry line may optionally reference one. Never hard-deleted; use <see cref="SetActive"/>
/// to retire one.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/custom-dimensions")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class CustomDimensionsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListCustomDimensionsQuery(includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new custom dimension. The code must be unique and cannot be changed afterward.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateCustomDimensionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Activates or deactivates a custom dimension.</summary>
    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetCustomDimensionActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record SetActiveRequest(bool IsActive);
}
