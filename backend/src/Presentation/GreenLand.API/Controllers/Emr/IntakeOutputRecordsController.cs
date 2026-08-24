using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.IntakeOutputRecords.Commands.RecordIntakeOutput;
using GreenLand.Application.Features.Emr.IntakeOutputRecords.Queries.GetIntakeOutputTotalsForPatient;
using GreenLand.Application.Features.Emr.IntakeOutputRecords.Queries.ListIntakeOutputForPatient;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/intake-output")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class IntakeOutputRecordsController(ISender sender) : ControllerBase
{
    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, [FromQuery] Guid? afterId, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListIntakeOutputForPatientQuery(patientId, afterId, pageSize == 0 ? 20 : pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("patient/{patientId:guid}/totals")]
    public async Task<IActionResult> GetTotals(Guid patientId, [FromQuery] DateTimeOffset from, [FromQuery] DateTimeOffset to, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetIntakeOutputTotalsForPatientQuery(patientId, from, to), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Record(RecordIntakeOutputCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}
