using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Kits;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Emergency carts, code carts and procedure kits (spec §38, §14; HIS-079): their standard contents,
/// the physical units with the lots sealed inside them, and the cycle of break-seal, use and
/// reconciliation. Assembling a kit issues real stock; reconciling it returns what came back.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/kits")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class MedicationKitsController(ISender sender) : ControllerBase
{
    /// <summary>The agreed contents of each cart or kit.</summary>
    [HttpGet("templates")]
    public async Task<IActionResult> Templates(
        [FromQuery] Guid? pharmacyLocationId, [FromQuery] bool activeOnly = true, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new KitTemplatesQuery(pharmacyLocationId, activeOnly), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates or re-approves a template.</summary>
    [HttpPut("templates")]
    public async Task<IActionResult> SaveTemplate([FromBody] SaveKitTemplateRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new SaveKitTemplateCommand(
                request.Id, request.Code, request.NameEn, request.NameAr, request.Kind,
                request.PharmacyLocationId, request.ExpiryWarningDays, request.Lines, request.Notes),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>The kit board: every unit, where it stands, its seal, and what is about to expire inside it.</summary>
    [HttpGet]
    public async Task<IActionResult> Kits(
        [FromQuery] Guid? templateId,
        [FromQuery] Guid? wardId,
        [FromQuery] Guid? pharmacyLocationId,
        [FromQuery] MedicationKitStatus? status,
        [FromQuery] bool expiringOnly = false,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new KitInstancesQuery(templateId, wardId, pharmacyLocationId, status, expiringOnly), cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Fills a cart or kit to its template and seals it, issuing the contents out of pharmacy stock.</summary>
    [HttpPost("assemble")]
    public async Task<IActionResult> Assemble([FromBody] AssembleKitRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new AssembleKitCommand(
                request.KitTemplateId, request.Code, request.SealNumber, request.KitInstanceId,
                request.WardId, request.LocationNote),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Breaks the seal, recording who opened it and for whom.</summary>
    [HttpPost("{id:guid}/break-seal")]
    public async Task<IActionResult> BreakSeal(Guid id, [FromBody] BreakSealRequest? request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new BreakKitSealCommand(id, request?.PatientId, request?.EncounterId, request?.ProcedureReference, request?.Reason),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>The post-case count: what the patient got and what came back, per lot.</summary>
    [HttpPost("{id:guid}/reconcile")]
    public async Task<IActionResult> Reconcile(Guid id, [FromBody] ReconcileKitRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ReconcileKitCommand(id, request.Components, request.WitnessUserId, request.Notes), cancellationToken);

        return result.ToActionResult(this);
    }

    public sealed record SaveKitTemplateRequest(
        Guid? Id,
        string Code,
        string NameEn,
        string? NameAr,
        MedicationKitKind Kind,
        Guid PharmacyLocationId,
        int ExpiryWarningDays,
        IReadOnlyList<KitTemplateLineInput> Lines,
        string? Notes = null);

    public sealed record AssembleKitRequest(
        Guid KitTemplateId,
        string Code,
        string SealNumber,
        Guid? KitInstanceId = null,
        Guid? WardId = null,
        string? LocationNote = null);

    public sealed record BreakSealRequest(
        Guid? PatientId = null,
        Guid? EncounterId = null,
        string? ProcedureReference = null,
        string? Reason = null);

    public sealed record ReconcileKitRequest(
        IReadOnlyList<KitComponentOutcomeInput> Components,
        Guid? WitnessUserId = null,
        string? Notes = null);
}
