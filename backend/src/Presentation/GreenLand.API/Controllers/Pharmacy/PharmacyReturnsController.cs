using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Medication returns, waste and destruction (spec §28). Every return references the dispense line it
/// came from; the original dispense is never edited, because the doses did leave the shelf.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/returns")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PharmacyReturnsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? dispenseId, [FromQuery] Guid? patientId, [FromQuery] int limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPharmacyReturnsQuery(dispenseId, patientId, limit == 0 ? 100 : limit), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>What is still returnable against a dispense, with restock eligibility already worked out.</summary>
    [HttpGet("returnable/{dispenseId:guid}")]
    public async Task<IActionResult> Returnable(Guid dispenseId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetReturnableLinesQuery(dispenseId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Record(RecordPharmacyReturnCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}

/// <summary>
/// Dispensed vs administered vs returned for one order (spec §12, §27). Read-only, and deliberately
/// three numbers side by side: the MAR belongs to Nursing and pharmacy does not reconcile it away.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/fulfilment")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PharmacyFulfilmentController(ISender sender) : ControllerBase
{
    [HttpGet("orders/{pharmacyOrderId:guid}")]
    public async Task<IActionResult> Reconciliation(Guid pharmacyOrderId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetOrderFulfilmentReconciliationQuery(pharmacyOrderId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Records the ward hand-off of a finalized dispense.</summary>
    [HttpPut("dispenses/{dispenseId:guid}/delivered")]
    public async Task<IActionResult> MarkDelivered(
        Guid dispenseId, [FromBody] MarkDeliveredRequest request, CancellationToken cancellationToken)
    {
        var command = new MarkDispenseDeliveredCommand(dispenseId, request.ReceivedByUserId, request.Notes);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record MarkDeliveredRequest(Guid ReceivedByUserId, string? Notes);
