using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Environment;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Environmental monitoring for the IV room (spec §34; HIS-112): the work areas and what they are
/// allowed to be, the readings taken in them, and the excursions a breach raises over the batches
/// compounded while the room was out of specification.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/clean-room")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class CleanRoomController(ISender sender) : ControllerBase
{
    /// <summary>The monitored work areas, their limits, and when each was last read.</summary>
    [HttpGet("work-areas")]
    public async Task<IActionResult> WorkAreas(
        [FromQuery] Guid? pharmacyLocationId = null, [FromQuery] bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new CleanRoomWorkAreasQuery(pharmacyLocationId, includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Configures a new work area. It does not block releases until somebody says it should.</summary>
    [HttpPost("work-areas")]
    public async Task<IActionResult> CreateWorkArea(
        [FromBody] CreateWorkAreaRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new CreateCleanRoomWorkAreaCommand(
                request.PharmacyLocationId, request.Code, request.NameEn, request.NameAr, request.IsoClass,
                request.ReadingValidityMinutes, request.BlocksReleaseWithoutReading, request.Limits),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Changes a work area's limits, validity window, or whether it gates releases.</summary>
    [HttpPut("work-areas/{id:guid}")]
    public async Task<IActionResult> UpdateWorkArea(
        Guid id, [FromBody] UpdateWorkAreaRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new UpdateCleanRoomWorkAreaCommand(
                id, request.NameEn, request.NameAr, request.IsoClass, request.ReadingValidityMinutes,
                request.BlocksReleaseWithoutReading, request.IsActive, request.Limits),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>The readings taken, newest first.</summary>
    [HttpGet("readings")]
    public async Task<IActionResult> Readings(
        [FromQuery] Guid? workAreaId = null, [FromQuery] int limit = 100, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new EnvironmentalReadingsQuery(workAreaId, limit), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Records what the gauges said. A breach opens an excursion and sweeps the batches its window
    /// covers; a within-limits reading closes the open one and sweeps again.
    /// </summary>
    [HttpPost("readings")]
    public async Task<IActionResult> RecordReading(
        [FromBody] RecordReadingRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordEnvironmentalReadingCommand(request.WorkAreaId, request.Values, request.Notes),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Excursions awaiting a pharmacist; <c>pendingOnly=false</c> shows decided ones too.</summary>
    [HttpGet("excursions")]
    public async Task<IActionResult> Excursions(
        [FromQuery] bool pendingOnly = true, [FromQuery] Guid? workAreaId = null, [FromQuery] int limit = 100,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new EnvironmentalExcursionsQuery(pendingOnly, workAreaId, limit), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// The judgement: release the hold and leave each batch to its own independent check, or hold
    /// the batches with a coded reason and the assessment that justifies it.
    /// </summary>
    [HttpPost("excursions/{id:guid}/decision")]
    public async Task<IActionResult> DecideExcursion(
        Guid id, [FromBody] ExcursionDecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordEnvironmentalExcursionDecisionCommand(id, request.Decision, request.ReasonItemId, request.Notes),
            cancellationToken);

        return result.ToActionResult(this);
    }

    public sealed record CreateWorkAreaRequest(
        Guid PharmacyLocationId,
        string Code,
        string NameEn,
        string? NameAr = null,
        int? IsoClass = null,
        int ReadingValidityMinutes = 720,
        bool BlocksReleaseWithoutReading = false,
        IReadOnlyList<EnvironmentalLimitInput>? Limits = null);

    public sealed record UpdateWorkAreaRequest(
        string NameEn,
        string? NameAr = null,
        int? IsoClass = null,
        int ReadingValidityMinutes = 720,
        bool BlocksReleaseWithoutReading = false,
        bool IsActive = true,
        IReadOnlyList<EnvironmentalLimitInput>? Limits = null);

    public sealed record RecordReadingRequest(
        Guid WorkAreaId,
        IReadOnlyList<EnvironmentalReadingInput> Values,
        string? Notes = null);

    public sealed record ExcursionDecisionRequest(
        Domain.Entities.Pharmacy.EnvironmentalExcursionDecision Decision,
        Guid? ReasonItemId = null,
        string? Notes = null);
}
