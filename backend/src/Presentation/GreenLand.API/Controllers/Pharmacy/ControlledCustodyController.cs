using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Controlled-drug custody (spec §22, §47; HIS-090): who is authorized where, the destruction chain
/// from shelf to certificate, and the enhanced audit of who exported or read what.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/pharmacy/controlled")]
public sealed class ControlledCustodyController(ISender sender) : ControllerBase
{
    // ---- The custody matrix ---------------------------------------------------------------------

    [HttpGet("authorizations")]
    public async Task<IActionResult> Authorizations(
        [FromQuery] Guid? pharmacyLocationId, [FromQuery] bool activeOnly, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ControlledAuthorizationsQuery(pharmacyLocationId, activeOnly), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("authorizations")]
    public async Task<IActionResult> Grant(GrantControlledAuthorizationCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Withdraws an authorization. Never a delete: who was authorized last March is a question somebody asks.</summary>
    [HttpPost("authorizations/{id:guid}/withdraw")]
    public async Task<IActionResult> Withdraw(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new WithdrawControlledAuthorizationCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- The destruction chain --------------------------------------------------------------------

    [HttpGet("destructions")]
    public async Task<IActionResult> Destructions(
        [FromQuery] Guid? pharmacyLocationId,
        [FromQuery] ControlledDestructionStatus? status,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ControlledDestructionsQuery(pharmacyLocationId, status), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("destructions")]
    public async Task<IActionResult> Collect(CollectForDestructionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("destructions/{id:guid}/hold")]
    public async Task<IActionResult> Hold(Guid id, HoldRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new HoldForDestructionCommand(id, request.DestructionStoreReference), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("destructions/{id:guid}/destroy")]
    public async Task<IActionResult> Destroy(Guid id, DestroyRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new DestroyControlledStockCommand(id, request.WitnessUserId, request.MethodItemId, request.CertificateReference),
            cancellationToken);

        return result.ToActionResult(this);
    }

    // ---- Enhanced audit ---------------------------------------------------------------------------

    /// <summary>Exports the register for a window. The export is itself recorded.</summary>
    [HttpPost("export")]
    public async Task<IActionResult> Export(ExportControlledRegisterCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// The legally required period statement: opening, movements and closing per product, with any
    /// disagreement between the register and Inventory listed rather than netted away. Narrow it to
    /// one schedule with <c>controlledCategoryItemId</c>.
    /// </summary>
    [HttpGet("statement")]
    public async Task<IActionResult> Statement(
        [FromQuery] Guid pharmacyLocationId,
        [FromQuery] DateTimeOffset periodStart,
        [FromQuery] DateTimeOffset periodEnd,
        [FromQuery] Guid? controlledCategoryItemId = null,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new ControlledPeriodStatementQuery(pharmacyLocationId, periodStart, periodEnd, controlledCategoryItemId),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>
    /// Sends the period statement out of the building. Records who, what range, what format and a
    /// SHA-256 of the content — re-running the same period reproduces the same digest, which is what
    /// makes an export re-derivable.
    /// </summary>
    [HttpPost("statement/export")]
    public async Task<IActionResult> ExportStatement(
        ExportControlledPeriodStatementCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>A patient's controlled history. Reading it is recorded.</summary>
    [HttpGet("patients/{patientId:guid}/history")]
    public async Task<IActionResult> PatientHistory(Guid patientId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PatientControlledHistoryQuery(patientId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Who exported what, and who read whose controlled history.</summary>
    [HttpGet("access-log")]
    public async Task<IActionResult> AccessLog(
        [FromQuery] ControlledAccessKind? kind,
        [FromQuery] Guid? patientId,
        [FromQuery] Guid? userId,
        [FromQuery] int take,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ControlledAccessLogQuery(kind, patientId, userId, take <= 0 ? 200 : take), cancellationToken);

        return result.ToActionResult(this);
    }

    public sealed record HoldRequest(string? DestructionStoreReference);

    public sealed record DestroyRequest(Guid WitnessUserId, Guid? MethodItemId, string? CertificateReference);
}
