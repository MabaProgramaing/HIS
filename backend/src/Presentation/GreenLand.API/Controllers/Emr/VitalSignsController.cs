using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Vitals;
using GreenLand.Application.Features.Emr.Vitals.Commands.RecordVitalSigns;
using GreenLand.Application.Features.Emr.Vitals.Commands.CorrectVitalSigns;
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

    /// <summary>
    /// Corrects a reading: the original is marked entered in error (coded reason) and the corrected reading
    /// replaces it at the same observation time. Recorded observations are never edited in place.
    /// </summary>
    [HttpPost("{id:guid}/corrections")]
    public async Task<IActionResult> Correct(Guid id, [FromBody] CorrectVitalSignsRequest request, CancellationToken cancellationToken)
        => (await sender.Send(
            new CorrectVitalSignsCommand(
                id, request.ReasonItemId, request.TemperatureCelsius, request.SystolicBloodPressure, request.DiastolicBloodPressure,
                request.HeartRate, request.RespiratoryRate, request.OxygenSaturation, request.WeightKg, request.HeightCm,
                request.PainScore, request.BloodGlucose, request.ConsciousnessScore, request.Notes, request.ConsciousnessLevelItemId,
                request.IsOnSupplementalOxygen),
            cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/entered-in-error")]
    public async Task<IActionResult> MarkEnteredInError(Guid id, [FromBody] EnteredInErrorRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new MarkVitalSignsEnteredInErrorCommand(id, request.ReasonItemId), cancellationToken)).ToActionResult(this);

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

public sealed record CorrectVitalSignsRequest(
    Guid ReasonItemId,
    decimal? TemperatureCelsius,
    int? SystolicBloodPressure,
    int? DiastolicBloodPressure,
    int? HeartRate,
    int? RespiratoryRate,
    decimal? OxygenSaturation,
    decimal? WeightKg,
    decimal? HeightCm,
    int? PainScore,
    decimal? BloodGlucose,
    string? ConsciousnessScore,
    string? Notes,
    Guid? ConsciousnessLevelItemId = null,
    bool? IsOnSupplementalOxygen = null);

/// <summary>The coded reason ("reason-entered-in-error" catalog) an observation is withdrawn for.</summary>
public sealed record EnteredInErrorRequest(Guid ReasonItemId);
