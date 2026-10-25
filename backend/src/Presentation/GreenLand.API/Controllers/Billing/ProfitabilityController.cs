using GreenLand.API.Extensions;
using GreenLand.Application.Features.Billing.Profitability;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Profitability by dimension (spec §76): read-only analysis of posted activity by branch, department, project and
/// the other ledger dimensions. Cost, margin and net profit come back null to callers without those grants (spec §61).
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/profitability")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class ProfitabilityController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(
        [FromQuery] ProfitabilityDimension dimension,
        [FromQuery] DateOnly from,
        [FromQuery] DateOnly to,
        CancellationToken cancellationToken) =>
        (await sender.Send(new GetProfitabilityByDimensionQuery(dimension, from, to), cancellationToken)).ToActionResult(this);
}
