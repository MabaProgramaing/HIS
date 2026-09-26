using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Vitals;
using GreenLand.Application.Features.Emr.Vitals.Commands.RecordVitalSigns;
using GreenLand.Application.Features.Emr.Vitals.Commands.UpdateVitalSigns;
using GreenLand.Application.Features.Emr.Vitals.Queries.GetLatestVitalSignsForPatient;
using GreenLand.Application.Features.Emr.Vitals.Queries.ListVitalSignsForPatient;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/vital-signs")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class VitalSignsController(ISender sender) : ControllerBase
{
    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, [FromQuery] Guid? afterId, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListVitalSignsForPatientQuery(patientId, afterId, pageSize == 0 ? 20 : pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("patient/{patientId:guid}/latest")]
    public async Task<IActionResult> GetLatestForPatient(Guid patientId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetLatestVitalSignsForPatientQuery(patientId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Record(RecordVitalSignsCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateVitalSignsCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("early-warning-bands")]
    public async Task<IActionResult> GetEarlyWarningBands(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetEarlyWarningBandsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("early-warning-bands/import")]
    public async Task<IActionResult> ImportEarlyWarningBands(ImportEarlyWarningBandsCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("early-warning/{patientId:guid}/trend")]
    public async Task<IActionResult> GetEarlyWarningTrend(Guid patientId, [FromQuery] int take, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPatientEarlyWarningTrendQuery(patientId, take == 0 ? 20 : take), cancellationToken);
        return result.ToActionResult(this);
    }
}
