using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Doses;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Doses after preparation (spec §25, §27; HIS-094): the doses a ward did not give, what pharmacy
/// did about each one, and the dose-level count behind a pharmacist's review of an order.
/// </summary>
[ApiController]
[Authorize]
[Route("api/pharmacy/doses")]
public sealed class PharmacyDosesController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Doses the ward did not give and pharmacy has not accounted for. A dose is not chased the
    /// minute its time passes — <paramref name="windowMinutes"/> is how long the round gets.
    /// </summary>
    [HttpGet("reconcile")]
    public async Task<IActionResult> ToReconcile(
        [FromQuery] Guid? wardId, [FromQuery] int windowMinutes, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new DosesToReconcileQuery(wardId, windowMinutes <= 0 ? 60 : windowMinutes), cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Says what happened to a dose: returned, wasted, the dispense reversed, or nothing needed.</summary>
    [HttpPost("{id:guid}/disposition")]
    public async Task<IActionResult> RecordDisposition(
        Guid id, RecordDispositionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordDoseDispositionCommand(
                id, request.Action, request.PharmacyReturnId, request.ReasonItemId, request.Notes),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>The dose-level picture for one order, and whether the refusals on it are a pattern.</summary>
    [HttpGet("orders/{pharmacyOrderId:guid}/summary")]
    public async Task<IActionResult> Summary(Guid pharmacyOrderId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DoseReconciliationSummaryQuery(pharmacyOrderId), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record RecordDispositionRequest(
        DoseDispositionAction Action,
        Guid? PharmacyReturnId,
        Guid? ReasonItemId,
        string? Notes);
}
