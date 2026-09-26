using GreenLand.API.Extensions;
using GreenLand.Application.Features.Billing.InventoryPosting;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// The inventory posting map (spec §27): which ledger account each kind of stock movement books to -- Inventory,
/// GRNI, Consumption Expense, Cost of Goods Sold, write-offs and count variances -- centrally or per facility.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/inventory-posting-accounts")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class InventoryPostingAccountsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        (await sender.Send(new ListInventoryPostingAccountMapsQuery(), cancellationToken)).ToActionResult(this);

    /// <summary>Points a purpose at an account (null account switches the mapping off).</summary>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Set([FromBody] SetInventoryPostingAccountCommand command, CancellationToken cancellationToken) =>
        (await sender.Send(command, cancellationToken)).ToActionResult(this);
}
