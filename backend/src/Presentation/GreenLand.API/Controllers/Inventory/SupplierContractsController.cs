using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.SupplierContracts;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Supplier contracts and contract pricing (spec §27). A contract is the agreed price for an item
/// over an effective window; purchase orders are priced against whichever one is in force and any
/// departure is flagged rather than blocked.
///
/// Nothing here deletes a contract. Spec §27.3 requires an ended agreement to stay historically
/// accessible so a purchase order raised under it can still explain its price.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/supplier-contracts")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class SupplierContractsController(ISender sender) : ControllerBase
{
    /// <summary>Lists contracts.</summary>
    /// <param name="supplierId">Restricts results to one supplier.</param>
    /// <param name="status">Restricts results to one lifecycle status.</param>
    /// <param name="activeOnly">Only contracts actually in force today, effective dates included.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? supplierId,
        [FromQuery] Domain.Entities.Inventory.SupplierContractStatus? status,
        [FromQuery] bool activeOnly,
        CancellationToken ct)
    {
        var result = await sender.Send(new ListSupplierContractsQuery(supplierId, status, activeOnly), ct);
        return result.ToActionResult(this);
    }

    /// <summary>Gets one contract with its priced lines and volume breaks.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new GetSupplierContractByIdQuery(id), ct);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Purchase order lines priced away from their contract by more than tolerance (spec §27.3).
    /// A buyer's review worklist.
    /// </summary>
    [HttpGet("price-variances")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> PriceVariances([FromQuery] Guid? supplierId, CancellationToken ct)
    {
        var result = await sender.Send(new ListPriceVariancesQuery(supplierId), ct);
        return result.ToActionResult(this);
    }

    /// <summary>Drafts a contract. It prices nothing until it is activated.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Create(CreateSupplierContractCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command, ct);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Adds a priced item to the contract, effective from a date.</summary>
    [HttpPost("{id:guid}/lines")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> AddLine(Guid id, [FromBody] AddSupplierContractLineCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command with { ContractId = id }, ct);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Adds a quantity threshold at which the line's price drops (spec §27.2).</summary>
    [HttpPost("{id:guid}/lines/{lineId:guid}/volume-breaks")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> AddVolumeBreak(
        Guid id, Guid lineId, [FromBody] AddVolumeBreakCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command with { ContractId = id, LineId = lineId }, ct);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>
    /// Changes an item's price from a date forward. Never an overwrite: the current price is closed
    /// and a successor opens (spec §27.3), so orders raised under the old one stay explicable.
    /// </summary>
    [HttpPost("{id:guid}/reprice")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Reprice(
        Guid id, [FromBody] RepriceSupplierContractLineCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command with { ContractId = id }, ct);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Brings the contract into force. Approving is a distinct permission from drafting.</summary>
    [HttpPost("{id:guid}/activate")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Activate(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new ActivateSupplierContractCommand(id), ct);
        return result.ToActionResult(this);
    }

    /// <summary>Ends the contract early, with a reason. The record survives (spec §27.3).</summary>
    [HttpPost("{id:guid}/terminate")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Terminate(Guid id, [FromBody] TerminateContractRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new TerminateSupplierContractCommand(id, request.Reason), ct);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Sets a supplier's commercial standing (spec §26.1). Distinct from deactivating the record: a
    /// suspension is a sanction that carries a date and a reason.
    /// </summary>
    [HttpPost("/api/v{version:apiVersion}/inventory/suppliers/{supplierId:guid}/standing")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> SetStanding(
        Guid supplierId, [FromBody] SetSupplierStandingCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command with { SupplierId = supplierId }, ct);
        return result.ToActionResult(this);
    }
}

public sealed record TerminateContractRequest(string Reason);
