using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Stock;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Pharmacy stock read models (spec §8.1, §9; HIS-072): availability straight from Inventory's
/// ledger read models, and the three worklists the Inventory events maintain. Read only by
/// construction -- there is no endpoint here that changes a quantity, and there never will be
/// (spec §9: "do not permit pharmacy UI to directly edit on-hand quantities").
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PharmacyStockController(ISender sender) : ControllerBase
{
    /// <summary>The six quantities, eligible lots and alternative locations for a medication (or one product) at a pharmacy location.</summary>
    [HttpGet("locations/{id:guid}/availability")]
    public async Task<IActionResult> Availability(
        Guid id, [FromQuery] Guid? conceptId, [FromQuery] Guid? productId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PharmacyAvailabilityQuery(id, conceptId, productId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Availability of one Inventory item at every pharmacy location that stocks it -- what Item 360 shows for a medication.</summary>
    [HttpGet("stock/items/{itemId:guid}/availability")]
    public async Task<IActionResult> ItemAvailability(Guid itemId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PharmacyItemAvailabilityQuery(itemId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>One worklist: <c>low-stock</c>, <c>near-expiry</c> or <c>stock-out</c>.</summary>
    [HttpGet("stock/worklists/{kind}")]
    public async Task<IActionResult> Worklist(
        string kind, [FromQuery] Guid? locationId, [FromQuery] bool includeResolved, [FromQuery] int limit, CancellationToken cancellationToken)
    {
        if (!TryParseKind(kind, out var parsed))
            return NotFound();

        var result = await sender.Send(new PharmacyWorklistsQuery(parsed, locationId, includeResolved, limit == 0 ? 200 : limit), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("stock/worklists")]
    public async Task<IActionResult> WorklistCounts([FromQuery] Guid? locationId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PharmacyWorklistCountsQuery(locationId), cancellationToken);
        return result.ToActionResult(this);
    }

    private static bool TryParseKind(string kind, out PharmacyStockWorklistKind parsed)
    {
        switch (kind.Trim().ToLowerInvariant())
        {
            case "low-stock":
            case "lowstock":
                parsed = PharmacyStockWorklistKind.LowStock;
                return true;
            case "near-expiry":
            case "nearexpiry":
                parsed = PharmacyStockWorklistKind.NearExpiry;
                return true;
            case "stock-out":
            case "stockout":
                parsed = PharmacyStockWorklistKind.StockOut;
                return true;
            default:
                parsed = default;
                return false;
        }
    }
}
