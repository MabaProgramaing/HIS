using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.LandedCosts;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Landed cost (spec §131-132): the additional charges of a shipment -- shipping, customs, insurance,
/// handling, service fees -- allocated across its goods receipt lines by quantity, weight, value, volume or a
/// custom split, capitalised into their inventory cost and journalled against the accrual each charge's
/// biller will invoice.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/landed-costs")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class LandedCostsController(ISender sender) : ControllerBase
{
    /// <summary>Lists landed costs, newest first, optionally by status or for one goods receipt.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] LandedCostAllocationStatus? status, [FromQuery] Guid? goodsReceiptId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListLandedCostAllocationsQuery(status, goodsReceiptId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>One landed cost with its charges and each receipt line's share of them.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetLandedCostAllocationQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Goods receipts landed cost can be allocated to, with their batches.</summary>
    [HttpGet("receipt-candidates")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ReceiptCandidates([FromQuery] string? search, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListLandedCostReceiptCandidatesQuery(search), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Computes each receipt line's share of the charges without saving anything.</summary>
    [HttpPost("preview")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Preview(PreviewLandedCostAllocationQuery query, CancellationToken cancellationToken)
    {
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Records a Draft landed cost.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateLandedCostAllocationCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Capitalises the draft into the receipt lines' cost and journals it. Final.</summary>
    [HttpPut("{id:guid}/post")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Post(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PostLandedCostAllocationCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Takes a posted landed cost back out of the batches' cost with a reversing entry.</summary>
    [HttpPut("{id:guid}/reverse")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Reverse(Guid id, [FromQuery] DateOnly? reversalDate, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReverseLandedCostAllocationCommand(id, reversalDate), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelLandedCostAllocationCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
