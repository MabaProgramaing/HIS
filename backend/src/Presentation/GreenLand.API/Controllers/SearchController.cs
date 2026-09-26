using GreenLand.API.Extensions;
using GreenLand.Application.Features.Search;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers;

/// <summary>
/// The command palette's search (HIS-063): one call, every kind of the module the caller may read,
/// ranked exact-first and narrowed to the caller's facility where that applies.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/search")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class SearchController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] string q, [FromQuery] string? module, [FromQuery] int perType, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GlobalSearchQuery(q ?? string.Empty, module, perType == 0 ? 8 : perType), cancellationToken);
        return result.ToActionResult(this);
    }
}
