using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Labels;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Label layouts, the print record, and the barcode check (spec §26; HIS-081). The rendering of a
/// dispense label itself stays where HIS-053 put it; this is the configuration around it and the
/// audit behind it.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/labels")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PharmacyLabelsController(ISender sender) : ControllerBase
{
    /// <summary>The configured layouts, optionally for one class or facility.</summary>
    [HttpGet("templates")]
    public async Task<IActionResult> Templates(
        [FromQuery] PharmacyLabelClass? labelClass,
        [FromQuery] Guid? facilityId,
        [FromQuery] bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new PharmacyLabelTemplatesQuery(labelClass, facilityId, activeOnly), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates or edits a layout. A class's mandatory blocks cannot be switched off.</summary>
    [HttpPut("templates")]
    public async Task<IActionResult> SaveTemplate([FromBody] SaveLabelTemplateRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new SavePharmacyLabelTemplateCommand(
                request.Id, request.Code, request.NameEn, request.NameAr, request.LabelClass, request.FacilityId,
                request.WidthMm, request.HeightMm, request.LanguageOrder, request.Blocks, request.IsDefault),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Records that labels were printed; a reprint of a controlled or high-alert label needs a coded reason.</summary>
    [HttpPost("prints")]
    public async Task<IActionResult> RecordPrint([FromBody] RecordPrintRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordLabelPrintCommand(
                request.DispenseId, request.DispenseLineId, request.PharmacyLabelTemplateId, request.Copies,
                request.IsReprint, request.ReprintReasonItemId, request.ReprintComment),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>What has been printed, and what was reprinted and why.</summary>
    [HttpGet("prints")]
    public async Task<IActionResult> Prints(
        [FromQuery] Guid? dispenseId, [FromQuery] bool reprintsOnly = false, [FromQuery] int limit = 100,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new LabelPrintHistoryQuery(dispenseId, reprintsOnly, limit), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Checks a scanned code against a dispense line, and says how hard a mismatch should stop the scanner.</summary>
    [HttpGet("scan-check")]
    public async Task<IActionResult> CheckScan(
        [FromQuery] Guid dispenseLineId, [FromQuery] string code, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CheckLabelScanQuery(dispenseLineId, code ?? string.Empty), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record SaveLabelTemplateRequest(
        Guid? Id,
        string Code,
        string NameEn,
        string? NameAr,
        PharmacyLabelClass LabelClass,
        Guid? FacilityId,
        decimal WidthMm,
        decimal HeightMm,
        LabelLanguageOrder LanguageOrder,
        IReadOnlyList<LabelBlock> Blocks,
        bool IsDefault = false);

    public sealed record RecordPrintRequest(
        Guid DispenseId,
        Guid? DispenseLineId = null,
        Guid? PharmacyLabelTemplateId = null,
        int Copies = 1,
        bool IsReprint = false,
        Guid? ReprintReasonItemId = null,
        string? ReprintComment = null);
}
