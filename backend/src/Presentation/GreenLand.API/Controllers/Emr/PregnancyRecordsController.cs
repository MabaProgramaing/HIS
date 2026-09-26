using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.PregnancyRecords;
using GreenLand.Application.Features.Emr.PregnancyRecords.Commands.ConcludePregnancyRecord;
using GreenLand.Application.Features.Emr.PregnancyRecords.Commands.CreatePregnancyRecord;
using GreenLand.Application.Features.Emr.PregnancyRecords.Queries.ListPregnancyRecordsForPatient;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/pregnancy-records")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PregnancyRecordsController(ISender sender) : ControllerBase
{
    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPregnancyRecordsForPatientQuery(patientId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreatePregnancyRecordCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/conclude")]
    public async Task<IActionResult> Conclude(Guid id, [FromBody] ConcludePregnancyRecordRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ConcludePregnancyRecordCommand(id, request.Status, request.ConcludedDate, request.Outcome), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("labor-workspace/{patientId:guid}")]
    public async Task<IActionResult> LaborWorkspace(Guid patientId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetLaborWorkspaceQuery(patientId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/labor")]
    public async Task<IActionResult> StartLabor(Guid id, [FromBody] StartLaborRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new StartLaborCommand(id, request.StartedAt, request.MembranesRupturedAt), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("labor/{laborId:guid}/observations")]
    public async Task<IActionResult> RecordObservation(Guid laborId, [FromBody] RecordLaborObservationRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordLaborObservationCommand(
                laborId, request.ObservedAt, request.CervicalDilationCm, request.DescentFifthsPalpable,
                request.FetalHeartRate, request.ContractionsPerTenMinutes, request.ContractionDurationSeconds,
                request.Liquor, request.MouldingGrade, request.MaternalPulse, request.MaternalSystolicBp,
                request.MaternalDiastolicBp, request.MaternalTemperatureCelsius, request.Notes),
            cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("labor/{laborId:guid}/membrane-rupture")]
    public async Task<IActionResult> RecordMembraneRupture(Guid laborId, [FromBody] RecordMembraneRuptureRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RecordMembraneRuptureCommand(laborId, request.RupturedAt), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("labor/{laborId:guid}/cancel")]
    public async Task<IActionResult> CancelLabor(Guid laborId, [FromBody] CancelLaborRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelLaborCommand(laborId, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("labor/{laborId:guid}/delivery")]
    public async Task<IActionResult> RecordDelivery(Guid laborId, [FromBody] RecordDeliveryRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordDeliveryCommand(
                laborId, request.DeliveredAt, request.Mode, request.Perineum, request.PlacentaComplete,
                request.EstimatedBloodLossMl, request.Notes, request.Newborns),
            cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Links a newborn to the baby's own patient chart (HIS-216). A separate call from recording the
    /// delivery, because the baby is registered as a patient afterwards -- see
    /// <see cref="LinkNewbornChartCommand"/> for why that ordering is the entity's own design.
    /// </summary>
    [HttpPut("newborns/{newbornId:guid}/chart")]
    public async Task<IActionResult> LinkNewbornChart(
        Guid newbornId, [FromBody] LinkNewbornChartRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new LinkNewbornChartCommand(newbornId, request.NewbornPatientId), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record LinkNewbornChartRequest(Guid NewbornPatientId);

public sealed record ConcludePregnancyRecordRequest(PregnancyStatus Status, DateOnly ConcludedDate, string? Outcome);

public sealed record StartLaborRequest(DateTimeOffset? StartedAt, DateTimeOffset? MembranesRupturedAt);

public sealed record RecordLaborObservationRequest(
    DateTimeOffset? ObservedAt,
    int? CervicalDilationCm,
    int? DescentFifthsPalpable,
    int? FetalHeartRate,
    int? ContractionsPerTenMinutes,
    int? ContractionDurationSeconds,
    LiquorState? Liquor,
    int? MouldingGrade,
    int? MaternalPulse,
    int? MaternalSystolicBp,
    int? MaternalDiastolicBp,
    decimal? MaternalTemperatureCelsius,
    string? Notes);

public sealed record RecordMembraneRuptureRequest(DateTimeOffset? RupturedAt);

public sealed record CancelLaborRequest(string Reason);

public sealed record RecordDeliveryRequest(
    DateTimeOffset? DeliveredAt,
    DeliveryMode Mode,
    PerineumOutcome Perineum,
    bool? PlacentaComplete,
    int? EstimatedBloodLossMl,
    string? Notes,
    IReadOnlyList<NewbornInput> Newborns);
