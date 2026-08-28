using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Triage.Commands.RecordTriage;
using GreenLand.Application.Features.Emr.Triage.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/triage")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class TriageController(ISender sender) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Record(RecordTriageCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, CancellationToken cancellationToken)
        => (await sender.Send(new ListTriageForPatientQuery(patientId), cancellationToken)).ToActionResult(this);

    [HttpGet("ed-board")]
    public async Task<IActionResult> GetEdBoard(CancellationToken cancellationToken)
        => (await sender.Send(new GetEmergencyDepartmentBoardQuery(), cancellationToken)).ToActionResult(this);
}
