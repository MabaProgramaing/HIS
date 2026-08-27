using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Procedures.Commands.RecordProcedure;
using GreenLand.Application.Features.Emr.Procedures.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/procedures")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ProceduresController(ISender sender) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Record(RecordProcedureCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, CancellationToken cancellationToken)
        => (await sender.Send(new ListProceduresForPatientQuery(patientId), cancellationToken)).ToActionResult(this);
}
