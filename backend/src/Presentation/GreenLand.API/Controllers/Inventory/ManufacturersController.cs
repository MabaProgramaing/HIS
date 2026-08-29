using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Manufacturers;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>Manufacturer / brand master data (spec §7.1). Never hard-deleted — retire via the active flag.</summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/manufacturers")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class ManufacturersController(ISender sender) : ControllerBase
{
    /// <summary>Lists manufacturers.</summary>
    /// <param name="includeInactive">Include manufacturers that have been deactivated.</param>
    /// <param name="search">Case-insensitive substring match against code or name.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] bool includeInactive, [FromQuery] string? search, CancellationToken ct)
    {
        var result = await sender.Send(new ListManufacturersQuery(includeInactive, search), ct);
        return result.ToActionResult(this);
    }

    /// <summary>Registers a manufacturer. Referenced by items and by stock lots for traceability.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Create(CreateManufacturerCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command, ct);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Renames or re-details a manufacturer. The code is the stable identifier and does not change.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateManufacturerCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command with { Id = id }, ct);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Activates or deactivates a manufacturer. Deactivating hides it from new selections without
    /// deleting it, so stock lots that already reference it still resolve.
    /// </summary>
    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveManufacturerRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new SetManufacturerActiveCommand(id, request.IsActive), ct);
        return result.ToActionResult(this);
    }
}

public sealed record SetActiveManufacturerRequest(bool IsActive);
