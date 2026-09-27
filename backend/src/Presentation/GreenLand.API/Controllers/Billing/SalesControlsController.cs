using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.SalesControls;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Sales controls (spec §124-125): minimum price and margin, discount ceilings, loss-making sales and restricted items,
/// and the approvals that let a document past them.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/sales-controls")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class SalesControlsController(ISender sender) : ControllerBase
{
    [HttpGet("policy")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPolicy(CancellationToken cancellationToken) =>
        (await sender.Send(new GetSalesControlPolicyQuery(), cancellationToken)).ToActionResult(this);

    [HttpPut("policy")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetPolicy(SetSalesControlPolicyCommand command, CancellationToken cancellationToken) =>
        (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpGet("items")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListItems(CancellationToken cancellationToken) =>
        (await sender.Send(new ListItemSalesControlsQuery(), cancellationToken)).ToActionResult(this);

    /// <summary>Sets an item's minimum price and restriction; clearing both removes its controls.</summary>
    [HttpPut("items/{itemId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetItem(Guid itemId, [FromBody] SetItemRequest request, CancellationToken cancellationToken) =>
        (await sender.Send(new SetItemSalesControlCommand(itemId, request.MinimumPrice, request.IsRestricted), cancellationToken)).ToActionResult(this);

    [HttpGet("check")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Check([FromQuery] SalesControlDocumentType documentType, [FromQuery] Guid documentId, CancellationToken cancellationToken) =>
        (await sender.Send(new CheckSalesControlsQuery(documentType, documentId), cancellationToken)).ToActionResult(this);

    [HttpGet("approvals")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListApprovals([FromQuery] SalesControlApprovalStatus? status, [FromQuery] Guid? documentId, CancellationToken cancellationToken) =>
        (await sender.Send(new ListSalesControlApprovalsQuery(status, documentId), cancellationToken)).ToActionResult(this);

    [HttpPost("approvals")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RequestApproval(RequestSalesControlApprovalCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    public sealed record SetItemRequest(decimal? MinimumPrice, bool IsRestricted);
}
