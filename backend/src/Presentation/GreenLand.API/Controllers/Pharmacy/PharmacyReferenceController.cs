using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Reference;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Reference lookups for pharmacy forms (spec §7). Serves the shared clinical catalogs behind a
/// pharmacy permission and an explicit allow-list, so pharmacy screens get structured selection
/// without inheriting an EMR grant.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/reference")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PharmacyReferenceController(ISender sender) : ControllerBase
{
    [HttpGet("lookup/{catalogCode}")]
    public async Task<IActionResult> Lookup(
        string catalogCode, [FromQuery] string? search, [FromQuery] int limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new SearchPharmacyLookupQuery(catalogCode, search, limit == 0 ? 20 : limit), cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>The catalog codes this endpoint serves, so a client does not have to hard-code the list.</summary>
    [HttpGet("catalogs")]
    public IActionResult Catalogs() => Ok(PharmacyLookupCatalogs.All);

    /// <summary>Users who can witness a controlled-drug movement or a destruction. Excludes the caller.</summary>
    [HttpGet("staff")]
    public async Task<IActionResult> Staff([FromQuery] string? search, [FromQuery] int limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SearchPharmacyStaffQuery(search, limit == 0 ? 20 : limit), cancellationToken);
        return result.ToActionResult(this);
    }
}
