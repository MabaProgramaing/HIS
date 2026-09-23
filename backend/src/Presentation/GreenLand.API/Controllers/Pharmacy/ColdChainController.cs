using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.ColdChain;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Cold chain in the pharmacy (spec §37; HIS-080): the reviews a temperature excursion raises, the
/// stability decision that releases or withdraws the affected lots, and the outpatient hand-off that
/// records how a refrigerated medicine left the building.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/cold-chain")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class ColdChainController(ISender sender) : ControllerBase
{
    /// <summary>Reviews awaiting a pharmacist; <c>pendingOnly=false</c> shows decided ones too.</summary>
    [HttpGet("reviews")]
    public async Task<IActionResult> Reviews(
        [FromQuery] bool pendingOnly = true, [FromQuery] Guid? warehouseId = null, [FromQuery] int limit = 100,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ColdChainReviewsQuery(pendingOnly, warehouseId, limit), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The stability judgement: release the lots, or withdraw them from use with the assessment that justifies it.</summary>
    [HttpPost("reviews/{id:guid}/decision")]
    public async Task<IActionResult> Decide(Guid id, [FromBody] ColdChainDecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RecordColdChainDecisionCommand(id, request.Decision, request.Notes), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The cold-chain hand-offs recorded for a dispense or a patient.</summary>
    [HttpGet("handoffs")]
    public async Task<IActionResult> Handoffs(
        [FromQuery] Guid? dispenseId, [FromQuery] Guid? patientId, [FromQuery] int limit = 100,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ColdChainHandoffsQuery(dispenseId, patientId, limit), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Records how a refrigerated dispense was packed and handed over.</summary>
    [HttpPost("handoffs")]
    public async Task<IActionResult> RecordHandoff([FromBody] ColdChainHandoffRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordColdChainHandoffCommand(
                request.DispenseId, request.Packaging, request.MinutesOutOfStorage,
                request.CounselingProvided, request.Notes),
            cancellationToken);

        return result.ToActionResult(this);
    }

    public sealed record ColdChainDecisionRequest(ColdChainDecision Decision, string? Notes = null);

    public sealed record ColdChainHandoffRequest(
        Guid DispenseId,
        ColdChainPackaging Packaging,
        int MinutesOutOfStorage,
        bool CounselingProvided,
        string? Notes = null);
}
