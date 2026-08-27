using GreenLand.API.Extensions;
using GreenLand.Application.Features.Inventory.Integration.Queries.GetIntegrationDiagnostics;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Read-only diagnostics for the Inventory integration boundary (spec §40, §46): the transactional
/// outbox backlog, failed events awaiting retry, and the links from Inventory documents to shared
/// workflow instances. Admin-only.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/integration")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class InventoryIntegrationController(ISender sender) : ControllerBase
{
    /// <summary>Outbox pending/failed/published counts, the most recent outbox rows, and external process references.</summary>
    [HttpGet("diagnostics")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDiagnostics(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetIntegrationDiagnosticsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }
}
