using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.ClinicalAlerts.Commands.AcknowledgeClinicalAlert;
using GreenLand.Application.Features.Emr.ClinicalAlerts.Queries.GetActiveAlertWorklist;
using GreenLand.Application.Features.Emr.ClinicalAlerts.Commands.OverrideClinicalAlert;
using GreenLand.Application.Features.Emr.ClinicalAlerts.Queries.ListClinicalAlertsForPatient;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

/// <summary>
/// No POST endpoint here by design (spec §62 "no hidden clinical automation") -- alerts are
/// system-generated only, created exclusively by rule-evaluation domain-event handlers in
/// Features/Emr/ClinicalAlerts/EventHandlers/. Only reviewing and responding to an alert is a
/// public operation.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/alerts")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ClinicalAlertsController(ISender sender) : ControllerBase
{
    [HttpGet("active-worklist")]
    public async Task<IActionResult> GetActiveWorklist(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetActiveAlertWorklistQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(
        Guid patientId, [FromQuery] ClinicalAlertStatus? status, [FromQuery] Guid? afterId, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new ListClinicalAlertsForPatientQuery(patientId, status, afterId, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/acknowledge")]
    public async Task<IActionResult> Acknowledge(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AcknowledgeClinicalAlertCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/override")]
    public async Task<IActionResult> Override(Guid id, [FromBody] OverrideClinicalAlertRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new OverrideClinicalAlertCommand(id, request.Reason, request.ReasonItemId), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record OverrideClinicalAlertRequest(string Reason, Guid? ReasonItemId = null);
