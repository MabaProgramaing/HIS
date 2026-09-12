using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.PatientConsumption;
using GreenLand.Application.Features.Inventory.PatientConsumption.Commands.RecordClinicalConsumption;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// The link between the stock ledger and the clinical record. These rows carry patient, encounter,
/// and procedure <em>identifiers only</em> — never names, diagnoses, or any other clinical content —
/// because inventory has no business holding that data, and a module that accumulated it would become
/// a second, unguarded patient record.
///
/// The inbound endpoints are the inventory-side integration contract. EMR, Pharmacy, OR and Lab call
/// them; nothing here reaches back into those systems.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/patient-consumption")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PatientConsumptionController(ISender sender) : ControllerBase
{
    /// <summary>
    /// The consumption report. Permission-gated separately from the rest of inventory: seeing what a
    /// warehouse issued is a different authorization question from seeing which patient received it.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? patientId,
        [FromQuery] Guid? procedureId,
        [FromQuery] Guid? itemId,
        [FromQuery] Guid? stockLotId,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListPatientConsumptionQuery(
            patientId, procedureId, itemId, stockLotId, afterId, pageSize == 0 ? 20 : pageSize);

        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Traces a batch in both directions: backward to the supplier, order, receipt and inspection it
    /// came from, and forward through every movement, patient and return it reached. Supply a lot id,
    /// lot number, serial, or patient — lot number is the usual entry point, since that is what a
    /// recall notice names.
    /// </summary>
    [HttpGet("trace")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Trace(
        [FromQuery] Guid? stockLotId,
        [FromQuery] string? lotNumber,
        [FromQuery] Guid? stockSerialId,
        [FromQuery] Guid? patientId,
        CancellationToken cancellationToken)
    {
        var query = new GetTraceChainQuery(stockLotId, lotNumber, stockSerialId, patientId);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Records consumption reported by a clinical system. Idempotent on the message id: a redelivered
    /// message is acknowledged without deducting stock twice, because at-least-once delivery is the
    /// normal case rather than an error. A message whose source system is "pharmacy" takes the
    /// stricter path, checking the batch against recall and expiry before anything is deducted.
    /// Sent through the pipeline like every other inventory command: the caller needs
    /// <c>inventory:integration:consume</c>, an invalid payload gets the standard validation error,
    /// and the posting is audited.
    /// </summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status403Forbidden, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Record(ClinicalConsumptionMessage message, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RecordClinicalConsumptionCommand(message), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Undoes a consumption. The caller states whether the stock physically comes back: an unopened
    /// box returns to the shelf, an opened vial does not, and the system cannot tell which from the
    /// record alone. A return leg is posted only when it actually does — reversing the paperwork while
    /// silently re-creating stock that was discarded would corrupt the balance.
    /// </summary>
    [HttpPost("{id:guid}/reverse")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Reverse(Guid id, ReverseRequest request, CancellationToken cancellationToken)
    {
        var command = new ReversePatientConsumptionCommand(id, request.Reason, request.ReturnToStock, request.MessageId);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record ReverseRequest(string Reason, bool ReturnToStock, string? MessageId);
}
