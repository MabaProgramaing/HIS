using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Replenishment;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Replenishment recommendations for a pharmacy location, and the one click that turns them into an
/// Inventory department requisition (spec §11; HIS-076). The pharmacy computes the demand; Inventory
/// owns the document that satisfies it, so nothing here moves stock.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/replenishment")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PharmacyReplenishmentController(ISender sender) : ControllerBase
{
    /// <summary>Today's recommendations for one pharmacy location, most pressing first.</summary>
    [HttpGet("locations/{id:guid}")]
    public async Task<IActionResult> Recommendations(
        Guid id,
        [FromQuery] bool includeRequested,
        [FromQuery] bool recalculate,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReplenishmentRecommendationQuery(id, includeRequested, recalculate), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Recalculates the day's recommendations for one location, or for every active pharmacy when none is named.</summary>
    [HttpPost("recalculate")]
    public async Task<IActionResult> Recalculate([FromQuery] Guid? pharmacyLocationId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GenerateReplenishmentRecommendationsCommand(pharmacyLocationId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Turns the selected recommendations into one department requisition addressed to the supplying store.</summary>
    [HttpPost("requisitions")]
    public async Task<IActionResult> CreateRequisition(
        [FromBody] CreateRequisitionFromRecommendationsRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new CreateRequisitionFromRecommendationsCommand(
                request.PharmacyLocationId,
                request.RecommendationIds,
                request.SupplyingWarehouseId,
                request.Priority,
                request.NeededByDate,
                request.Notes),
            cancellationToken);

        return result.ToActionResult(this);
    }

    public sealed record CreateRequisitionFromRecommendationsRequest(
        Guid PharmacyLocationId,
        IReadOnlyList<Guid> RecommendationIds,
        Guid? SupplyingWarehouseId = null,
        DepartmentRequisitionPriority Priority = DepartmentRequisitionPriority.Routine,
        DateOnly? NeededByDate = null,
        string? Notes = null);
}
