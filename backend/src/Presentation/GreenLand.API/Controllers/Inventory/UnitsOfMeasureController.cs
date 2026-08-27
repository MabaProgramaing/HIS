using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.UnitsOfMeasure.Commands.CreateUnitOfMeasure;
using GreenLand.Application.Features.Inventory.UnitsOfMeasure.Commands.SetUnitOfMeasureActive;
using GreenLand.Application.Features.Inventory.UnitsOfMeasure.Commands.UpdateUnitOfMeasure;
using GreenLand.Application.Features.Inventory.UnitsOfMeasure.Queries.ListUnitsOfMeasure;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Manages units of measure (UOM) used to quantify items in the inventory item master. Units are
/// never hard-deleted; use <see cref="SetActive"/> to retire one.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/units-of-measure")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class UnitsOfMeasureController(ISender sender) : ControllerBase
{
    /// <summary>Lists units of measure, optionally filtered by a code/name search.</summary>
    /// <param name="includeInactive">When true, includes deactivated units in the results.</param>
    /// <param name="search">Case-insensitive substring match against unit code or name.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] bool includeInactive, [FromQuery] string? search, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListUnitsOfMeasureQuery(includeInactive, search), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new unit of measure. The unit code must be unique and cannot be changed afterward.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateUnitOfMeasureCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Updates a unit of measure's mutable fields. The unit code cannot be changed.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateUnitOfMeasureCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Activates or deactivates a unit of measure. Deactivated units are excluded from pickers by default.</summary>
    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetUnitOfMeasureActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}
