using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Pharmacy.ClinicalPharmacy;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Clinical pharmacy interventions (spec §32). The category, severity and outcome are typed so
/// acceptance rate and intervention mix are reportable; the recommendation and the prescriber's
/// answer stay narrative, because that is what they genuinely are.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/interventions")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class ClinicalPharmacyInterventionsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? patientId,
        [FromQuery] Guid? pharmacyOrderId,
        [FromQuery] InterventionOutcome? outcome,
        [FromQuery] InterventionType? interventionType,
        [FromQuery] bool pendingOnly,
        [FromQuery] int limit,
        CancellationToken cancellationToken)
    {
        var query = new ListInterventionsQuery(
            patientId, pharmacyOrderId, outcome, interventionType, pendingOnly, limit == 0 ? 100 : limit);

        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Acceptance rate and mix. Returns null for the rate when nothing has been decided yet.</summary>
    [HttpGet("statistics")]
    public async Task<IActionResult> Statistics(
        [FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetInterventionStatisticsQuery(fromDate, toDate), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Record(RecordInterventionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/outcome")]
    public async Task<IActionResult> RecordOutcome(
        Guid id, [FromBody] InterventionOutcomeRequest request, CancellationToken cancellationToken)
    {
        var command = new RecordInterventionOutcomeCommand(id, request.Outcome, request.PrescriberResponse);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record InterventionOutcomeRequest(InterventionOutcome Outcome, string? PrescriberResponse);
