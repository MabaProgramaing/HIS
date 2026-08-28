using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Consignment;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Consignment and vendor-managed inventory (spec §22).
///
/// The arrangement exists because possession and ownership come apart: the supplier's stock sits on
/// the hospital's shelves, pickable and counted like anything else, but the hospital owes nothing for
/// it until it is used. Consumption is the moment ownership transfers and a payable arises, at a price
/// frozen from the agreement then and there — because agreement prices change, and re-deriving the
/// price at invoicing time would silently re-bill history at today's rate.
///
/// Ownership rides on the stock lot rather than on a stock status: status answers "is this usable",
/// and a consigned batch has a usability status of its own — it can perfectly well be quarantined.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/consignment")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class ConsignmentController(ISender sender) : ControllerBase
{
    /// <summary>Lists consignment agreements, newest first, using cursor pagination.</summary>
    [HttpGet("agreements")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListAgreements(
        [FromQuery] string? search,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        [FromQuery] ConsignmentAgreementStatus? status,
        [FromQuery] ConsignmentModel? model,
        [FromQuery] Guid? supplierId,
        [FromQuery] Guid? warehouseId,
        CancellationToken cancellationToken)
    {
        var query = new ListConsignmentAgreementsQuery(
            search, afterId, pageSize == 0 ? 20 : pageSize, status, model, supplierId, warehouseId);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Gets one agreement.</summary>
    [HttpGet("agreements/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetAgreementById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetConsignmentAgreementByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// The agreement's items with what is actually on the shelf against each — how much of the
    /// supplier's stock the hospital is currently holding, which is the number both sides care about.
    /// </summary>
    [HttpGet("agreements/{id:guid}/lines")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetAgreementLines(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetConsignmentAgreementLinesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a draft agreement. Add items to it, then activate it.</summary>
    [HttpPost("agreements")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> CreateAgreement(
        CreateConsignmentAgreementCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetAgreementById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>Adds an item to the agreement, with the price consumption will be billed at.</summary>
    [HttpPost("agreements/{id:guid}/lines")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> AddLine(Guid id, AddLineRequest request, CancellationToken cancellationToken)
    {
        var command = new AddConsignmentLineCommand(
            id, request.ItemId, request.UnitPrice, request.CurrencyCode, request.TargetQuantity, request.ReorderPoint);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Removes an item from the agreement.</summary>
    [HttpDelete("agreements/{id:guid}/lines/{lineId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RemoveLine(Guid id, Guid lineId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RemoveConsignmentLineCommand(id, lineId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Activates the agreement so consigned stock can be received under it.</summary>
    [HttpPost("agreements/{id:guid}/activate")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> ActivateAgreement(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ActivateConsignmentAgreementCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Pauses the arrangement. Stock already on the shelf stays consigned — suspending stops new
    /// deliveries, it does not retroactively change who owns what is already there.
    /// </summary>
    [HttpPost("agreements/{id:guid}/suspend")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SuspendAgreement(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SuspendConsignmentAgreementCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Ends the arrangement. Refused while any of the supplier's stock is still on the shelf —
    /// terminating the paperwork does not settle their goods.
    /// </summary>
    [HttpPost("agreements/{id:guid}/terminate")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> TerminateAgreement(Guid id, TerminateRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new TerminateConsignmentAgreementCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Marks a received batch as the supplier's property, held under the given agreement.</summary>
    [HttpPost("lots/{stockLotId:guid}/consign")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> ConsignLot(Guid stockLotId, ConsignLotRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MarkLotConsignedCommand(stockLotId, request.AgreementId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Records that consigned stock was used. This is where ownership transfers and the payable arises,
    /// priced from the agreement as it stands at this moment.
    /// </summary>
    [HttpPost("consumptions")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RecordConsumption(
        RecordConsignmentConsumptionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Lists consumption awaiting settlement, or filtered by agreement and status.</summary>
    [HttpGet("consumptions")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListConsumptions(
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        [FromQuery] Guid? agreementId,
        [FromQuery] ConsumedConsignmentStatus? status,
        CancellationToken cancellationToken)
    {
        var query = new ListConsignmentConsumptionsQuery(afterId, pageSize == 0 ? 20 : pageSize, agreementId, status);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Records the supplier's invoice against a consumption.</summary>
    [HttpPost("consumptions/{id:guid}/invoice")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> InvoiceConsumption(Guid id, InvoiceRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new InvoiceConsignmentConsumptionCommand(id, request.SupplierInvoiceReference), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Marks an invoiced consumption as paid.</summary>
    [HttpPost("consumptions/{id:guid}/settle")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SettleConsumption(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SettleConsignmentConsumptionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Flags a billing disagreement. Does not reverse the stock movement — the goods were used
    /// regardless of who is right about the price.
    /// </summary>
    [HttpPost("consumptions/{id:guid}/dispute")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> DisputeConsumption(Guid id, DisputeRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DisputeConsignmentConsumptionCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// What a vendor-managed supplier should top up. Advisory only — under VMI the supplier decides
    /// and delivers, so this is a report they act on rather than an order the hospital raises.
    /// </summary>
    [HttpGet("replenishment")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetReplenishment([FromQuery] Guid? agreementId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetConsignmentReplenishmentQuery(agreementId), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record AddLineRequest(
        Guid ItemId, decimal UnitPrice, string CurrencyCode, decimal? TargetQuantity, decimal? ReorderPoint);

    public sealed record TerminateRequest(string? Reason);

    public sealed record ConsignLotRequest(Guid AgreementId);

    public sealed record InvoiceRequest(string SupplierInvoiceReference);

    public sealed record DisputeRequest(string Reason);
}
