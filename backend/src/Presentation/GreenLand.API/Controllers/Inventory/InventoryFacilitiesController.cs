using GreenLand.API.Extensions;
using GreenLand.Application.Features.Inventory.Facilities;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>The facilities the inventory shell's facility context can be set to.</summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/facilities")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class InventoryFacilitiesController(ISender sender) : ControllerBase
{
    /// <summary>Lists the active facilities (id, code, name) for a caller who may read across facilities.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListInventoryFacilitiesQuery(), cancellationToken);
        return result.ToActionResult(this);
    }
}
