using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Oncology;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// The approved chemotherapy regimen library and the dose bands an order is judged against
/// (spec §35; HIS-113): protocols and their versions, placing a compounding order in a cycle and
/// day, and the coded reason plus second check an off-protocol dose needs.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/oncology-protocols")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class OncologyProtocolsController(ISender sender) : ControllerBase
{
    /// <summary>The regimen library. <c>publishedVersionsOnly</c> hides drafts, which is what a picker wants.</summary>
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] bool includeInactive = false,
        [FromQuery] bool publishedVersionsOnly = false,
        [FromQuery] string? search = null,
        [FromQuery] int limit = 100,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new OncologyProtocolsQuery(includeInactive, publishedVersionsOnly, search, limit), cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Creates a protocol, or renames an existing one.</summary>
    [HttpPost]
    public async Task<IActionResult> Save([FromBody] SaveProtocolRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new SaveOncologyProtocolCommand(
                request.Id, request.Code, request.NameEn, request.NameAr,
                request.TumourGroupItemId, request.TreatmentIntentItemId),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Drafts a version, or re-drafts one that has not been published. Days and bands are replaced wholesale.</summary>
    [HttpPost("{protocolId:guid}/versions")]
    public async Task<IActionResult> SaveVersion(
        Guid protocolId, [FromBody] SaveVersionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new SaveOncologyProtocolVersionCommand(
                protocolId, request.VersionId, request.CycleLengthDays, request.NumberOfCycles,
                request.Reference, request.Notes, request.Days),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Approves a version for treatment. Only a published version may be treated under.</summary>
    [HttpPost("versions/{id:guid}/publish")]
    public async Task<IActionResult> Publish(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PublishOncologyProtocolVersionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Withdraws a version. It is never deleted: courses given under it still have to explain themselves.</summary>
    [HttpPost("versions/{id:guid}/retire")]
    public async Task<IActionResult> Retire(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RetireOncologyProtocolVersionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Names the regimen, cycle and day a compounding order fulfils, and returns what that makes of
    /// its doses.
    /// </summary>
    [HttpPost("orders/{compoundingOrderId:guid}/placement")]
    public async Task<IActionResult> Place(
        Guid compoundingOrderId, [FromBody] PlacementRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new PlaceOrderInProtocolCommand(
                compoundingOrderId, request.OncologyProtocolVersionId, request.CycleNumber, request.DayNumber),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>How each drug on an order compared to the regimen's band for its day.</summary>
    [HttpGet("orders/{compoundingOrderId:guid}/dose-checks")]
    public async Task<IActionResult> DoseChecks(Guid compoundingOrderId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new OrderDoseBandChecksQuery(compoundingOrderId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Records the coded clinical reason for a dose outside the regimen's band.</summary>
    [HttpPost("dose-checks/{id:guid}/deviation")]
    public async Task<IActionResult> RecordDeviation(
        Guid id, [FromBody] DeviationRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RecordDoseDeviationCommand(id, request.ReasonItemId, request.Notes), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The second pharmacist's agreement with a recorded deviation. Refuses a self-check.</summary>
    [HttpPost("dose-checks/{id:guid}/second-check")]
    public async Task<IActionResult> SecondCheck(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SecondCheckDoseDeviationCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record SaveProtocolRequest(
        Guid? Id,
        string Code,
        string NameEn,
        string? NameAr = null,
        Guid? TumourGroupItemId = null,
        Guid? TreatmentIntentItemId = null);

    public sealed record SaveVersionRequest(
        Guid? VersionId,
        int CycleLengthDays,
        int? NumberOfCycles,
        string? Reference,
        string? Notes,
        IReadOnlyList<OncologyProtocolDayInput> Days);

    public sealed record PlacementRequest(Guid OncologyProtocolVersionId, int CycleNumber, int DayNumber);

    public sealed record DeviationRequest(Guid ReasonItemId, string? Notes = null);
}
