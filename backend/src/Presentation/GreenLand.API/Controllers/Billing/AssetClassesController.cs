using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.AssetClasses.Commands.CreateAssetClass;
using GreenLand.Application.Features.Billing.AssetClasses.Commands.SetAssetClassActive;
using GreenLand.Application.Features.Billing.AssetClasses.Queries.ListAssetClasses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Manages the asset class classification (spec §36) -- the finer-grained classification within one
/// asset category a Fixed Asset can carry (e.g. category "IT Equipment" -> class "Laptops"). Never
/// hard-deleted; use <see cref="SetActive"/> to retire one.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/asset-classes")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class AssetClassesController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] bool includeInactive, [FromQuery] Guid? assetCategoryId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListAssetClassesQuery(includeInactive, assetCategoryId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new asset class under an existing, active asset category. The code must be unique and cannot be changed afterward.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateAssetClassCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Activates or deactivates an asset class.</summary>
    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetAssetClassActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record SetActiveRequest(bool IsActive);
}
