using GreenLand.API.Extensions;
using GreenLand.Application.Features.Billing.Dashboard;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// The CEO/CFO financial dashboard (spec §74-77, §201-203): read-only aggregates over the posted ledger and open
/// invoices. Cost, margin, net profit and cash figures come back null to callers without those grants (spec §61).
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/dashboard")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class FinancialDashboardController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get([FromQuery] DateOnly? asOf, CancellationToken cancellationToken) =>
        (await sender.Send(new GetFinancialDashboardQuery(asOf), cancellationToken)).ToActionResult(this);
}
