using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.AccessLog;
using GreenLand.Application.Features.Emr.RecordCorrections;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/record-corrections")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class RecordCorrectionsController(ISender sender) : ControllerBase
{
    [HttpGet("worklist")]
    public async Task<IActionResult> GetWorklist(CancellationToken cancellationToken)
        => (await sender.Send(new GetOpenRecordCorrectionWorklistQuery(), cancellationToken)).ToActionResult(this);

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, CancellationToken cancellationToken)
        => (await sender.Send(new ListRecordCorrectionsForPatientQuery(patientId), cancellationToken)).ToActionResult(this);

    [HttpPost]
    // Named Submit, not Request: an action called Request hides ControllerBase.Request, so
    // HttpContext's request object becomes unreachable by name anywhere in this controller.
    public async Task<IActionResult> Submit(RequestRecordCorrectionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? Created(string.Empty, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/review")]
    public async Task<IActionResult> Review(Guid id, [FromBody] ReviewRecordCorrectionRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new ReviewRecordCorrectionCommand(id, request.Approve, request.Notes), cancellationToken))
            .ToActionResult(this);

    [HttpPut("{id:guid}/withdraw")]
    public async Task<IActionResult> Withdraw(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new WithdrawRecordCorrectionCommand(id), cancellationToken)).ToActionResult(this);
}

public sealed record ReviewRecordCorrectionRequest(bool Approve, string? Notes);

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/access-log")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class AccessLogController(ISender sender) : ControllerBase
{
    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, [FromQuery] int limit, CancellationToken cancellationToken)
        => (await sender.Send(new GetPatientAccessLogQuery(patientId, limit <= 0 ? 200 : limit), cancellationToken))
            .ToActionResult(this);
}
