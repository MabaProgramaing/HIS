using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Handover;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/handover")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class HandoverController(ISender sender) : ControllerBase
{
    [HttpGet("board")]
    public async Task<IActionResult> GetBoard(
        [FromQuery] Guid? wardId,
        [FromQuery] DateOnly shiftDate,
        [FromQuery] NursingShift shift,
        CancellationToken cancellationToken)
        => (await sender.Send(new GetHandoverBoardQuery(wardId, shiftDate, shift), cancellationToken)).ToActionResult(this);

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, CancellationToken cancellationToken)
        => (await sender.Send(new ListHandoversForPatientQuery(patientId), cancellationToken)).ToActionResult(this);

    [HttpPost]
    public async Task<IActionResult> Record(RecordNursingHandoverCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? Created(string.Empty, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateNursingHandoverCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        return (await sender.Send(command, cancellationToken)).ToActionResult(this);
    }

    [HttpPut("{id:guid}/acknowledge")]
    public async Task<IActionResult> Acknowledge(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new AcknowledgeNursingHandoverCommand(id), cancellationToken)).ToActionResult(this);
}
