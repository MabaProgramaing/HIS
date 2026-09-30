using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.FloorStock;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Ward floor stock (spec §38; HIS-078): what a ward is approved to hold, what it holds now — read
/// from Inventory's balances, never a pharmacy-side number — and the top-ups, each of which is a real
/// Inventory transfer.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/floor-stock")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class FloorStockController(ISender sender) : ControllerBase
{
    /// <summary>The approved floor-stock lists, optionally for one ward or one serving pharmacy.</summary>
    [HttpGet("lists")]
    public async Task<IActionResult> Lists(
        [FromQuery] Guid? wardId, [FromQuery] Guid? pharmacyLocationId, [FromQuery] bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new FloorStockListsQuery(wardId, pharmacyLocationId, activeOnly), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates or re-approves a ward's list.</summary>
    [HttpPut("lists")]
    public async Task<IActionResult> SaveList([FromBody] SaveFloorStockListRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new SaveFloorStockListCommand(
                request.Id,
                request.WardId,
                request.PharmacyLocationId,
                request.DestinationWarehouseId,
                request.DestinationLocationId,
                request.ResponsibleNurseManagerUserId,
                request.Method,
                request.ConsumptionWindowDays,
                request.Lines,
                request.Notes),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>What the ward holds now against its par levels, and what a run would propose today.</summary>
    [HttpGet("lists/{id:guid}/status")]
    public async Task<IActionResult> Status(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new FloorStockStatusQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Runs a replenishment: proposes the top-up and sends it as an Inventory transfer.</summary>
    [HttpPost("lists/{id:guid}/replenish")]
    public async Task<IActionResult> Replenish(Guid id, [FromBody] RunReplenishmentRequest? request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RunFloorStockReplenishmentCommand(id, request?.Method, request?.OnlyProductIds, request?.Notes),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>The top-ups sent to a ward, newest first.</summary>
    [HttpGet("replenishments")]
    public async Task<IActionResult> Replenishments(
        [FromQuery] Guid? floorStockListId, [FromQuery] Guid? wardId, [FromQuery] bool openOnly = false,
        [FromQuery] int limit = 100, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new FloorStockReplenishmentsQuery(floorStockListId, wardId, openOnly, limit), cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>The ward signs for a delivery; controlled or high-alert contents need a witness who is not the receiver.</summary>
    [HttpPost("replenishments/{id:guid}/receipt")]
    public async Task<IActionResult> ConfirmReceipt(Guid id, [FromBody] ConfirmReceiptRequest? request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ConfirmFloorStockReceiptCommand(id, request?.WitnessUserId, request?.Notes), cancellationToken);

        return result.ToActionResult(this);
    }

    public sealed record SaveFloorStockListRequest(
        Guid? Id,
        Guid WardId,
        Guid PharmacyLocationId,
        Guid DestinationWarehouseId,
        Guid? DestinationLocationId,
        Guid? ResponsibleNurseManagerUserId,
        FloorStockReplenishmentMethod Method,
        int ConsumptionWindowDays,
        IReadOnlyList<FloorStockLineInput> Lines,
        string? Notes = null);

    public sealed record RunReplenishmentRequest(
        FloorStockReplenishmentMethod? Method = null,
        IReadOnlyList<Guid>? OnlyProductIds = null,
        string? Notes = null);

    public sealed record ConfirmReceiptRequest(Guid? WitnessUserId = null, string? Notes = null);
}
