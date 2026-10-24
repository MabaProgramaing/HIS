using GreenLand.API.Extensions;
using GreenLand.Application.Features.FacilityLayout;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.FacilityLayout;

/// <summary>
/// The hospital building for the 3D map: its floors, spaces and ward beds, and each floor's plan
/// image. Plan images live in <c>FacilityPlans/{building}/</c> next to the API and are only ever
/// served from here, to a signed-in user allowed to see the map (facility:map:read).
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/facility")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class FacilityLayoutController(ISender sender, IWebHostEnvironment environment) : ControllerBase
{
    [HttpGet("layout")]
    public async Task<IActionResult> GetLayout([FromQuery] string? building, CancellationToken cancellationToken)
        => (await sender.Send(new GetFacilityLayoutQuery(building), cancellationToken)).ToActionResult(this);

    [HttpGet("floors/{floorId:guid}/plan")]
    public async Task<IActionResult> GetFloorPlan(Guid floorId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetFacilityFloorPlanQuery(floorId), cancellationToken);
        if (result.IsFailure)
            return result.ToActionResult(this);

        // Both parts come from the database, but a path is still built from them: keep each to one
        // plain segment so nothing stored there can walk out of the plans folder.
        var building = Path.GetFileName(result.Value.BuildingCode);
        var file = Path.GetFileName(result.Value.PlanFile);
        if (building != result.Value.BuildingCode || file != result.Value.PlanFile)
            return NotFound();

        var root = Path.Combine(environment.ContentRootPath, "FacilityPlans");
        var path = Path.GetFullPath(Path.Combine(root, building, file));
        if (!path.StartsWith(Path.GetFullPath(root) + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            || !System.IO.File.Exists(path))
            return NotFound();

        Response.Headers.CacheControl = "private, max-age=86400";
        return PhysicalFile(path, "image/webp");
    }
}
