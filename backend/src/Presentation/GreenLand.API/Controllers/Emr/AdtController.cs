using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Adt.Commands.AdmitPatient;
using GreenLand.Application.Features.Emr.Adt.Commands.DischargeAdmission;
using GreenLand.Application.Features.Emr.Adt.Commands.ManageStructure;
using GreenLand.Application.Features.Emr.Adt.Commands.TransferAdmission;
using GreenLand.Application.Features.Emr.Adt.Queries;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Application.Features.Emr.Adt.Queries.GetIcuBoard;
using GreenLand.Application.Features.Emr.Adt.Queries.GetInpatientCensus;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/adt")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class AdtController(ISender sender) : ControllerBase
{
    [HttpGet("wards")]
    public async Task<IActionResult> ListWards([FromQuery] bool includeInactive, CancellationToken cancellationToken)
        => (await sender.Send(new ListWardsQuery(includeInactive), cancellationToken)).ToActionResult(this);

    [HttpPost("wards")]
    public async Task<IActionResult> CreateWard(CreateWardCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpGet("wards/{wardId:guid}/rooms")]
    public async Task<IActionResult> ListRooms(Guid wardId, CancellationToken cancellationToken)
        => (await sender.Send(new ListRoomsQuery(wardId), cancellationToken)).ToActionResult(this);

    [HttpPost("rooms")]
    public async Task<IActionResult> CreateRoom(CreateRoomCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpGet("rooms/{roomId:guid}/beds")]
    public async Task<IActionResult> ListBeds(Guid roomId, CancellationToken cancellationToken)
        => (await sender.Send(new ListBedsQuery(roomId), cancellationToken)).ToActionResult(this);

    [HttpPost("beds")]
    public async Task<IActionResult> CreateBed(CreateBedCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpPut("beds/{bedId:guid}/service")]
    public async Task<IActionResult> SetBedServiceState(Guid bedId, [FromBody] SetBedServiceRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new SetBedServiceStateCommand(bedId, request.InService), cancellationToken)).ToActionResult(this);

    [HttpGet("beds/available")]
    public async Task<IActionResult> ListAvailableBeds([FromQuery] Guid? wardId, CancellationToken cancellationToken)
        => (await sender.Send(new ListAvailableBedsQuery(wardId), cancellationToken)).ToActionResult(this);

    [HttpPost("admissions")]
    public async Task<IActionResult> Admit(AdmitPatientCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpGet("admissions/patient/{patientId:guid}")]
    public async Task<IActionResult> ListAdmissionsForPatient(Guid patientId, CancellationToken cancellationToken)
        => (await sender.Send(new ListAdmissionsForPatientQuery(patientId), cancellationToken)).ToActionResult(this);

    [HttpGet("icu-board")]
    public async Task<IActionResult> GetIcuBoard([FromQuery] Guid? wardId, CancellationToken cancellationToken)
        => (await sender.Send(new GetIcuBoardQuery(wardId), cancellationToken)).ToActionResult(this);

    [HttpGet("census")]
    public async Task<IActionResult> GetCensus([FromQuery] Guid? wardId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetInpatientCensusQuery(wardId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("admissions/active")]
    public async Task<IActionResult> ListActiveAdmissions([FromQuery] Guid? wardId, CancellationToken cancellationToken)
        => (await sender.Send(new ListActiveAdmissionsQuery(wardId), cancellationToken)).ToActionResult(this);

    [HttpPost("admissions/{admissionId:guid}/transfers")]
    public async Task<IActionResult> Transfer(Guid admissionId, [FromBody] TransferAdmissionRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new TransferAdmissionCommand(
            admissionId, request.ToBedId, request.ToProviderId, request.IsIcuTransfer, request.ReasonItemId, request.Reason), cancellationToken)).ToActionResult(this);

    [HttpGet("admissions/{admissionId:guid}/transfers")]
    public async Task<IActionResult> ListTransfers(Guid admissionId, CancellationToken cancellationToken)
        => (await sender.Send(new ListTransfersForAdmissionQuery(admissionId), cancellationToken)).ToActionResult(this);

    [HttpPut("admissions/{admissionId:guid}/plan-discharge")]
    public async Task<IActionResult> PlanDischarge(Guid admissionId, [FromBody] PlanDischargeRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new PlanAdmissionDischargeCommand(admissionId, request.PlannedDischargeAt), cancellationToken)).ToActionResult(this);

    [HttpPut("admissions/{admissionId:guid}/discharge")]
    public async Task<IActionResult> Discharge(Guid admissionId, [FromBody] DischargeRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new DischargeAdmissionCommand(admissionId, request.Disposition), cancellationToken)).ToActionResult(this);

    [HttpPut("admissions/{admissionId:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid admissionId, [FromBody] CancelAdmissionRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new CancelAdmissionCommand(admissionId, request.Reason), cancellationToken)).ToActionResult(this);
}

public sealed record SetBedServiceRequest(bool InService);

public sealed record TransferAdmissionRequest(
    Guid? ToBedId, Guid? ToProviderId, bool IsIcuTransfer = false, Guid? ReasonItemId = null, string? Reason = null);

public sealed record PlanDischargeRequest(DateTimeOffset PlannedDischargeAt);

public sealed record DischargeRequest(EncounterDispositionType Disposition);

public sealed record CancelAdmissionRequest(string Reason);
