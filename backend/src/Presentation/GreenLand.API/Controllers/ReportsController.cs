using GreenLand.API.Extensions;
using GreenLand.Application.Features.Reports;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers;

/// <summary>
/// The reports hub (HIS-069): the catalogue narrowed to what the caller may open, and the caller's
/// own saved filter sets. A report runs by navigation; a CSV comes from the list endpoint behind it
/// with <c>?format=csv</c>, in the language of the <c>Accept-Language</c> header.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/reports")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class ReportsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? module, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListReportsQuery(module), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("saved-filters")]
    public async Task<IActionResult> SavedFilters([FromQuery] string? reportKey, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListMySavedReportFiltersQuery(reportKey), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("saved-filters")]
    public async Task<IActionResult> SaveFilter([FromBody] SaveReportFilterCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpDelete("saved-filters/{id:guid}")]
    public async Task<IActionResult> DeleteFilter(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeleteReportFilterCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
