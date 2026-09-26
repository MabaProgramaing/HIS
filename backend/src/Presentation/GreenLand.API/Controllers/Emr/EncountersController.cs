using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Emr.Encounters.Commands.CancelEncounter;
using GreenLand.Application.Features.Emr.Encounters.Commands.CompleteEncounter;
using GreenLand.Application.Features.Emr.Encounters.Commands.OpenEncounter;
using GreenLand.Application.Features.Emr.Encounters.Commands.TransferEncounter;
using GreenLand.Application.Features.Emr.Encounters.Queries.GetOpenEncounterBoard;
using GreenLand.Application.Features.Emr.Encounters.Queries.GetEncounterById;
using GreenLand.Application.Features.Emr.Encounters.Queries.ListEncountersForPatient;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/encounters")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class EncountersController(ISender sender) : ControllerBase
{
    [HttpGet("open-board")]
    public async Task<IActionResult> GetOpenBoard(
        [FromQuery] Guid? departmentItemId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetOpenEncounterBoardQuery(departmentItemId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetEncounterByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(
        Guid patientId,
        [FromQuery] DateTimeOffset? fromDate,
        [FromQuery] DateTimeOffset? toDate,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListEncountersForPatientQuery(patientId, fromDate, toDate, afterId, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Open(OpenEncounterCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id, [FromBody] CompleteEncounterRequest? request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompleteEncounterCommand(id, request?.Disposition, request?.DispositionNotes), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CancelEncounterRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelEncounterCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/transfer")]
    public async Task<IActionResult> Transfer(Guid id, [FromBody] TransferEncounterRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new TransferEncounterCommand(id, request.Department, request.Location, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record CancelEncounterRequest(string Reason);

public sealed record CompleteEncounterRequest(EncounterDispositionType? Disposition, string? DispositionNotes);

public sealed record TransferEncounterRequest(string? Department, string? Location, string Reason);
