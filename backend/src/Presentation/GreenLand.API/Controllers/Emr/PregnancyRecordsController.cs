using GreenLand.API.Extensions;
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
}

public sealed record ConcludePregnancyRecordRequest(PregnancyStatus Status, DateOnly ConcludedDate, string? Outcome);
