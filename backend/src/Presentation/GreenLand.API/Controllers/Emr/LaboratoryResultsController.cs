using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.LaboratoryResults.Commands.AcknowledgeCriticalLabResult;
using GreenLand.Application.Features.Emr.LaboratoryResults.Commands.CorrectLaboratoryResult;
using GreenLand.Application.Features.Emr.LaboratoryResults.Commands.RecordLaboratoryResult;
using GreenLand.Application.Features.Emr.LaboratoryResults.Commands.VerifyLaboratoryResult;
using GreenLand.Application.Features.Emr.LaboratoryResults.Queries.GetCriticalLabWorklist;
using GreenLand.Application.Features.Emr.LaboratoryResults.Queries.ListLaboratoryResultsForOrder;
using GreenLand.Application.Features.Emr.LaboratoryResults.Queries.ListLaboratoryResultsForPatient;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/lab-results")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class LaboratoryResultsController(ISender sender) : ControllerBase
{
    [HttpGet("critical-worklist")]
    public async Task<IActionResult> GetCriticalWorklist(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCriticalLabWorklistQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, [FromQuery] Guid? afterId, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListLaboratoryResultsForPatientQuery(patientId, afterId, pageSize == 0 ? 20 : pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("order/{orderId:guid}")]
    public async Task<IActionResult> ListForOrder(Guid orderId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListLaboratoryResultsForOrderQuery(orderId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Record(RecordLaboratoryResultCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/verify")]
    public async Task<IActionResult> Verify(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new VerifyLaboratoryResultCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/correction")]
    public async Task<IActionResult> Correct(Guid id, [FromBody] CorrectLaboratoryResultRequest request, CancellationToken cancellationToken)
    {
        var command = new CorrectLaboratoryResultCommand(
            id, request.NumericResult, request.TextResult, request.AbnormalFlag, request.CriticalFlag, request.Interpretation, request.Comments);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/acknowledge-critical")]
    public async Task<IActionResult> AcknowledgeCritical(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AcknowledgeCriticalLabResultCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record CorrectLaboratoryResultRequest(
    decimal? NumericResult, string? TextResult, bool AbnormalFlag, bool CriticalFlag, string? Interpretation, string? Comments);
