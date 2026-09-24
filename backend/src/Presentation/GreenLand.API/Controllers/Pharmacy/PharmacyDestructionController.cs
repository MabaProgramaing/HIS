using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Destruction;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Waste and destruction beyond controlled drugs (spec §28; HIS-124): the batch, its lines, the
/// signatures, the Inventory write-off and the certificate. Controlled stock has its own chain and
/// its own controller -- a controlled medication is refused here on purpose.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/pharmacy/destruction")]
public sealed class PharmacyDestructionController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Batches(
        [FromQuery] Guid? pharmacyLocationId,
        [FromQuery] DestructionBatchStatus? status,
        [FromQuery] int limit,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new DestructionBatchesQuery(pharmacyLocationId, status, limit == 0 ? 100 : limit), cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>What was destroyed over a period and why, with the controlled half counted beside it.</summary>
    [HttpGet("waste-report")]
    public async Task<IActionResult> WasteReport(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? pharmacyLocationId,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new WasteReportQuery(fromDate, toDate, pharmacyLocationId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Open(OpenDestructionBatchCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/lines")]
    public async Task<IActionResult> AddLine(Guid id, AddLineRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new AddDestructionLineCommand(
                id, request.MedicationProductId, request.Quantity, request.Reason, request.StockLotId, request.ReasonItemId),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Authorises the batch. A witness is required where policy says so, and never the authoriser.</summary>
    [HttpPost("{id:guid}/authorise")]
    public async Task<IActionResult> Authorise(Guid id, AuthoriseRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AuthoriseDestructionBatchCommand(id, request.WitnessUserId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Carries the destruction out. The stock leaves the ledger here and does not come back.</summary>
    [HttpPost("{id:guid}/destroy")]
    public async Task<IActionResult> Destroy(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DestroyBatchCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/certificate")]
    public async Task<IActionResult> AttachCertificate(
        Guid id, AttachCertificateRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new AttachDestructionCertificateCommand(id, request.AttachmentId), cancellationToken);

        return result.ToActionResult(this);
    }

    public sealed record AddLineRequest(
        Guid MedicationProductId,
        decimal Quantity,
        DisposalReason Reason,
        Guid? StockLotId,
        Guid? ReasonItemId);

    public sealed record AuthoriseRequest(Guid? WitnessUserId);

    public sealed record AttachCertificateRequest(Guid AttachmentId);
}
